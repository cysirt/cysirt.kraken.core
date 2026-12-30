using PeNet;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorModule
    {
        /// <returns>Null if the file does not exist or the collection failed.</returns>
        public static ICyDataModule? Collect(string fileName, ICyCoreConfiguration coreConfiguration)
        {
            fileName = CyFileForensic.NormalizePath(fileName);

            if (File.Exists(fileName))
            {
                try
                {
                    // Once per file, also for concurrent collectors
                    return CyCacheModule.GetOrAdd(fileName, key =>
                    {
                        var module = new CyDataModule
                        {
                            File = CyDataCollectorFile.Collect(key)
                        };

                        // Hashing and the signature check read the whole file, seconds for large files
                        CyCancellation.ThrowIfRequested();

                        CollectContent(key, module, coreConfiguration);

                        return module;
                    });
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of module data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
            else
            {
                CyLog.Warning($"File \"{fileName}\" does not exist");
            }

            return null;
        }

        // Opened and parsed once for all steps
        private static void CollectContent(string fileName, CyDataModule module, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                using var file = CyFileForensic.OpenRead(fileName);

                PeFile? peFile = CyPortableExecutable.Parse(file.SafeFileHandle);

                module.FileVersionInformation = CyDataCollectorFileVersionInformation.Collect(fileName, peFile);
                module.PortableExecutable = CyDataCollectorPortableExecutable.Collect(fileName, peFile, coreConfiguration);

                CyCancellation.ThrowIfRequested();

                module.Authenticode = CyDataCollectorAuthenticode.Collect(fileName, file.SafeFileHandle, peFile);
            }
            catch (IOException e)
            {
                CyLog.Warning($"Reading module data of file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }
    }
}
