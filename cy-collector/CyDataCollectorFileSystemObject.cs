using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects module data for portable executables, shell link data for links and file data for other files, always
    /// with the data that is available (e.g. without hashes for a file that cannot be read).
    /// </summary>
    internal class CyDataCollectorFileSystemObject
    {
        // Links followed in a row, protects against link loops
        private const int MaxLinkDepth = 8;

        /// <returns>Null if the file does not exist.</returns>
        public static ICyDataFileSystemObject? Collect(string? fileName, ICyCoreConfiguration coreConfiguration)
        {
            return Collect(fileName, coreConfiguration, 0);
        }

        private static ICyDataFileSystemObject? Collect(string? fileName, ICyCoreConfiguration coreConfiguration, int linkDepth)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            // Before every file: reading and hashing the files takes most of the time of a collection
            CyCancellation.ThrowIfRequested();

            try
            {
                fileName = CyFileForensic.NormalizePath(fileName);

                // Before File.Exists, which would contact the server already
                if (CyFileForensic.IsNetworkPath(fileName))
                {
                    CyLog.Debug($"File system object \"{fileName}\" not collected, network path");

                    return null;
                }

                if (!File.Exists(fileName))
                {
                    // Common for historical artifacts, the callers decide about a warning or a summary
                    CyLog.Debug($"File system object \"{fileName}\" does not exist");

                    return null;
                }

                return CyCacheFileKind.GetOrAdd(fileName, static key => new CyCacheFileKindEntry(GetKind(key))).Kind switch
                {
                    CyFileKind.Module => CyDataCollectorModule.Collect(fileName, coreConfiguration),
                    CyFileKind.ShellLink => CollectShellLink(fileName, coreConfiguration, linkDepth),
                    _ => CyDataCollectorFile.Collect(fileName)
                };
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of file system object for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        // A file that cannot be read is a plain file: its size, attributes and times are still available
        private static CyFileKind GetKind(string fileName)
        {
            try
            {
                return CyFileForensic.IsPortableExecutable(fileName) ? CyFileKind.Module : CyLnkResolver.IsShellLink(fileName) ? CyFileKind.ShellLink : CyFileKind.File;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Debug($"File \"{fileName}\" not readable, collected without content (reason: \"{e.ToMessage()}\")");

                return CyFileKind.File;
            }
        }

        // Not cached: the target is collected through the caches, and links are rare
        private static CyDataShellLink CollectShellLink(string fileName, ICyCoreConfiguration coreConfiguration, int linkDepth)
        {
            var shellLink = new CyDataShellLink
            {
                File = CyDataCollectorFile.Collect(fileName)
            };

            try
            {
                shellLink.TargetPath = CyLnkResolver.GetTargetPath(fileName);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the target of link \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            if (shellLink.TargetPath == null)
            {
                return shellLink;
            }

            if (linkDepth >= MaxLinkDepth)
            {
                CyLog.Warning($"Target of link \"{fileName}\" not collected, maximum link depth of {MaxLinkDepth} reached");
            }
            else
            {
                shellLink.FileObjectTarget = Collect(shellLink.TargetPath, coreConfiguration, linkDepth + 1);
            }

            return shellLink;
        }
    }
}
