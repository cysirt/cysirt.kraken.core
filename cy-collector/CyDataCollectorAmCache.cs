using System.Diagnostics;

using cysirt.foundation;

using Amcache;
using Amcache.Classes;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the content of the AmCache hive.
    /// </summary>
    internal class CyDataCollectorAmCache : ICyDataCollector
    {
        private const string DataName = "am-cache";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            if (!CyPrivileges.IsAdministrator())
            {
                CyLog.Warning($"Collection of {DataName} data failed, administrative permissions required");

                return null;
            }

            var timer = Stopwatch.StartNew();

            var resultData = new CyDataAmCache();

            try
            {
                string fileName = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"appcompat\Programs\Amcache.hve");

                var (hiveNew, hiveOld) = ReadHive(fileName);

                if (hiveNew != null)
                {
                    var resultCollectionProgram = new List<ICyDataAmCacheProgramNew>();

                    foreach (var item in hiveNew.ProgramsEntries)
                    {
                        CyCancellation.ThrowIfRequested();

                        var dataAmCacheProgram = Collect(item, coreConfiguration);

                        if (dataAmCacheProgram != null)
                        {
                            resultCollectionProgram.Add(dataAmCacheProgram);
                        }
                    }

                    resultData.ProgramNew = resultCollectionProgram.Count > 0 ? [.. resultCollectionProgram] : null;

                    var resultCollectionUnassociatedFile = new List<ICyDataAmCacheFileNew>();

                    foreach (var item in hiveNew.UnassociatedFileEntries)
                    {
                        CyCancellation.ThrowIfRequested();

                        var dataAmCacheFile = Collect(item, coreConfiguration);

                        if (dataAmCacheFile != null)
                        {
                            resultCollectionUnassociatedFile.Add(dataAmCacheFile);
                        }
                    }

                    resultData.UnassociatedFileNew = resultCollectionUnassociatedFile.Count > 0 ? [.. resultCollectionUnassociatedFile] : null;
                }
                else
                {
                    var resultCollectionProgram = new List<ICyDataAmCacheProgramOld>();

                    foreach (var item in hiveOld!.ProgramsEntries)
                    {
                        CyCancellation.ThrowIfRequested();

                        var dataAmCacheProgram = Collect(item, coreConfiguration);

                        if (dataAmCacheProgram != null)
                        {
                            resultCollectionProgram.Add(dataAmCacheProgram);
                        }
                    }

                    resultData.ProgramOld = resultCollectionProgram.Count > 0 ? [.. resultCollectionProgram] : null;

                    var resultCollectionUnassociatedFile = new List<ICyDataAmCacheFileOld>();

                    foreach (var item in hiveOld!.UnassociatedFileEntries)
                    {
                        CyCancellation.ThrowIfRequested();

                        var dataAmCacheFile = Collect(item, coreConfiguration);

                        if (dataAmCacheFile != null)
                        {
                            resultCollectionUnassociatedFile.Add(dataAmCacheFile);
                        }
                    }

                    resultData.UnassociatedFileOld = resultCollectionUnassociatedFile.Count > 0 ? [.. resultCollectionUnassociatedFile] : null;
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");

                return null;
            }

            if (coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.AmCache))
            {
                LogMissingFiles(resultData);
            }

            var container = new CyDataContainer<ICyDataAmCache>
            {
                Name = DataName,
                Data = (
                            resultData.ProgramNew?.Length > 0 ||
                            resultData.UnassociatedFileNew?.Length > 0 ||
                            resultData.ProgramOld?.Length > 0 ||
                            resultData.UnassociatedFileOld?.Length > 0
                       )
                       ? resultData
                       : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: {timer.ToDuration()})");

            return container;
        }

        // Programs removed long ago (e.g. deleted attacker tools) are expected: one summary instead of an entry per file
        private static void LogMissingFiles(CyDataAmCache resultData)
        {
            var files = (resultData.ProgramNew ?? []).SelectMany(program => program.Files ?? []).Select(file => (file.Path, file.FileObject))
                .Concat((resultData.UnassociatedFileNew ?? []).Select(file => (file.Path, file.FileObject)))
                .Concat((resultData.ProgramOld ?? []).SelectMany(program => program.FileLinks ?? []).Select(link => (Path: link.File, link.FileObject)))
                .Concat((resultData.ProgramOld ?? []).SelectMany(program => program.Files ?? []).Select(file => (file.Path, file.FileObject)))
                .Concat((resultData.UnassociatedFileOld ?? []).Select(file => (file.Path, file.FileObject)))
                .Where(file => file.Path != null)
                .ToList();

            var missing = files.Count(file => file.FileObject == null);

            if (missing > 0)
            {
                CyLog.Information($"File of {missing} of {files.Count} entries not collected (removed since or not accessible)");
            }
        }

        private static ICyDataFileSystemObject? CollectFileObject(string? fileName, ICyCoreConfiguration coreConfiguration) =>
            coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.AmCache) ? CyDataCollectorFileSystemObject.Collect(fileName, coreConfiguration) : null;

        // Windows Installer (MsiExec.exe /X{product}) has no uninstaller file of the program
        private static string? GetUninstaller(string? uninstallString)
        {
            var fileName = CyExecutablePath.FromCommandLine(uninstallString);

            return string.Equals(Path.GetFileName(fileName), "msiexec.exe", StringComparison.OrdinalIgnoreCase) ? null : fileName;
        }

        private static (AmcacheNew? New, AmcacheOld? Old) ReadHive(string fileName) => WithRetry(() => Silenced<(AmcacheNew?, AmcacheOld?)>(() =>
            Helper.IsNewFormat(fileName, false) ? (new AmcacheNew(fileName, true, false), null) : (null, new AmcacheOld(fileName, true, false))));

        // Windows keeps the hive locked, so the library reads it from the disk: fails while Windows is writing it
        private static T WithRetry<T>(Func<T> read)
        {
            const int maximumAttempts = 5;

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return read();
                }
                catch (Exception e) when (e is not OperationCanceledException && attempt < maximumAttempts)
                {
                    var delay = TimeSpan.FromSeconds(1 << (attempt - 1));

                    CyLog.Information($"AmCache hive not readable, probably being written, next attempt in {delay.TotalSeconds:0} s (reason: \"{e.ToMessage()}\")");

                    CyCancellation.Token.WaitHandle.WaitOne(delay);
                    CyCancellation.ThrowIfRequested();
                }
            }
        }

        // The parser library writes its progress to the console
        private static T Silenced<T>(Func<T> parse)
        {
            var console = Console.Out;

            Console.SetOut(TextWriter.Null);

            try
            {
                return parse();
            }
            finally
            {
                Console.SetOut(console);
            }
        }
        private static ICyDataAmCacheProgramNew? Collect(ProgramsEntryNew entry, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                var dataAmCacheProgram = new CyDataAmCacheProgramNew()
                {
                    BundleManifestPath = entry.BundleManifestPath,
                    FileObjectBundleManifest = CollectFileObject(entry.BundleManifestPath, coreConfiguration),
                    HiddenArp = entry.HiddenArp,
                    InboxModernApp = entry.InboxModernApp,
                    InstallDate = entry.InstallDate?.ToStringIso(),
                    InstallDateArpLastModified = entry.InstallDateArpLastModified,
                    InstallDateMsi = entry.InstallDateMsi?.ToStringIso(),
                    InstallDateFromLinkFile = entry.InstallDateFromLinkFile,
                    Language = entry.Language,
                    ManifestPath = entry.ManifestPath,
                    FileObjectManifest = CollectFileObject(entry.ManifestPath, coreConfiguration),
                    MsiPackageCode = entry.MsiPackageCode,
                    MsiProductCode = entry.MsiProductCode,
                    Name = entry.Name,
                    OsVersionAtInstallTime = entry.OSVersionAtInstallTime,
                    PackageFullName = entry.PackageFullName,
                    ProgramId = entry.ProgramId,
                    ProgramInstanceId = entry.ProgramInstanceId,
                    Publisher = entry.Publisher,
                    RegistryKeyPath = entry.RegistryKeyPath,
                    RootDirPath = entry.RootDirPath,
                    Source = entry.Source,
                    StoreAppType = entry.StoreAppType,
                    Type = entry.Type,
                    UninstallString = entry.UninstallString,
                    FileObjectUninstall = CollectFileObject(GetUninstaller(entry.UninstallString), coreConfiguration),
                    Version = entry.Version,
                    Manufacturer = entry.Manufacturer,
                    KeyLastWriteTimestamp = entry.KeyLastWriteTimestamp.ToStringIso(),
                };

                var resultCollection = new List<ICyDataAmCacheFileNew>();

                foreach (var item in entry.FileEntries)
                {
                    CyCancellation.ThrowIfRequested();

                    var dataAmCacheFile = Collect(item, coreConfiguration);

                    if (dataAmCacheFile != null)
                    {
                        resultCollection.Add(dataAmCacheFile);
                    }
                }

                dataAmCacheProgram.Files = resultCollection.Count > 0 ? [.. resultCollection] : null;

                return dataAmCacheProgram;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} program entry (new) failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static ICyDataAmCacheFileNew? Collect(FileEntryNew entry, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                var data = new CyDataAmCacheFileNew()
                {
                    BinaryType = entry.BinaryType,
                    BinFileVersion = entry.BinFileVersion,
                    BinProductVersion = entry.BinProductVersion,
                    Sha1 = entry.SHA1,
                    OsComponent = entry.IsOsComponent,
                    PeFile = entry.IsPeFile,
                    Language = entry.Language,
                    LinkDate = entry.LinkDate?.ToStringIso(),
                    LongPathHash = entry.LongPathHash,
                    Path = entry.FullPath,
                    FileObject = CollectFileObject(entry.FullPath, coreConfiguration),
                    Name = entry.Name,
                    ApplicationName = entry.ApplicationName,
                    ProductName = entry.ProductName,
                    ProductVersion = entry.ProductVersion,
                    ProgramId = entry.ProgramId,
                    Publisher = entry.Publisher,
                    Size = entry.Size,
                    Usn = entry.Usn,
                    Version = entry.Version,
                    FileExtension = entry.FileExtension,
                    Description = entry.Description,
                    FileKeyLastWriteTimes = entry.FileKeyLastWriteTimestamp.ToStringIso(),
                };

                return data;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} file entry (new) failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static ICyDataAmCacheProgramOld? Collect(ProgramsEntryOld entry, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                var dataAmCacheProgram = new CyDataAmCacheProgramOld()
                {
                    ProgramName_0 = entry.ProgramName_0,
                    ProgramVersion_1 = entry.ProgramVersion_1,
                    VendorName_2 = entry.VendorName_2,
                    LanguageCode_3 = entry.LanguageCode_3,
                    InstallSource_6 = entry.InstallSource_6,
                    UninstallRegistryKey_7 = entry.UninstallRegistryKey_7,
                    UnknownGuid_10 = entry.UnknownGuid_10,
                    UnknownGuid_12 = entry.UnknownGuid_12,
                    UninstallGuid_11 = entry.UninstallGuid_11,
                    UnknownDword_5 = entry.UnknownDword_5,
                    UnknownDword_13 = entry.UnknownDword_13,
                    UnknownDword_14 = entry.UnknownDword_14,
                    UnknownDword_15 = entry.UnknownDword_15,
                    UnknownBytes_16 = entry.UnknownBytes_16,
                    UnknownQWord_17 = entry.UnknownQWord_17,
                    UnknownDword_18 = entry.UnknownDword_18,
                    InstallDateEpoch_a = entry.InstallDateEpoch_a?.ToStringIso(),
                    InstallDateEpoch_b = entry.InstallDateEpoch_b?.ToStringIso(),
                    PathsList_d = entry.PathsList_d,
                    UninstallGuid_f = entry.UninstallGuid_f,
                    ProgramId = entry.ProgramID,
                    LastWriteTime = entry.LastWriteTimestamp.ToStringIso()
                };

                var resultCollectionProgramFile = new List<ICyDataAmCacheProgramFile>();

                foreach (var item in entry.FilesLinks)
                {
                    CyCancellation.ThrowIfRequested();

                    var dataAmCacheProgramFile = new CyDataAmCacheProgramFile()
                    {
                        SourceGuid = item.SourceGuid,
                        File = item.FileEntry,
                        FileObject = CollectFileObject(item.FileEntry, coreConfiguration)
                    };

                    resultCollectionProgramFile.Add(dataAmCacheProgramFile);
                }

                dataAmCacheProgram.FileLinks = resultCollectionProgramFile.Count > 0 ? [.. resultCollectionProgramFile] : null;

                var resultCollectionFileOld = new List<ICyDataAmCacheFileOld>();

                foreach (var item in entry.FileEntries)
                {
                    CyCancellation.ThrowIfRequested();

                    var dataAmCacheFile = Collect(item, coreConfiguration);

                    if (dataAmCacheFile != null)
                    {
                        resultCollectionFileOld.Add(dataAmCacheFile);
                    }
                }

                dataAmCacheProgram.Files = resultCollectionFileOld.Count > 0 ? [.. resultCollectionFileOld] : null;

                return dataAmCacheProgram;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} program entry (old) failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static ICyDataAmCacheFileOld? Collect(FileEntryOld entry, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                var result = new CyDataAmCacheFileOld()
                {
                    MftEntryNumber = entry.MFTEntryNumber,
                    MftSequenceNumber = entry.MFTSequenceNumber,
                    ProductName = entry.ProductName,
                    CompanyName = entry.CompanyName,
                    FileVersionString = entry.FileVersionString,
                    FileVersionNumber = entry.FileVersionNumber,
                    FileDescription = entry.FileDescription,
                    Path = entry.FullPath,
                    FileObject = CollectFileObject(entry.FullPath, coreConfiguration),
                    FileExtension = entry.FileExtension,
                    PeHeaderHash = entry.PEHeaderHash,
                    ProgramId = entry.ProgramID,
                    Sha1 = entry.SHA1,
                    FileId = entry.FileID,
                    VolumeId = entry.VolumeID,
                    SwitchBackContext = entry.SwitchBackContext,
                    ProgramName = entry.ProgramName,
                    BinProductVersion = entry.BinProductVersion,
                    BinFileVersion = entry.BinFileVersion,
                    LinkerVersion = entry.LinkerVersion,
                    BinaryType = entry.BinaryType,
                    Local = entry.IsLocal,
                    GuessProgramId = entry.GuessProgramID,
                    LanguageId = entry.LanguageID,
                    FileSize = entry.FileSize,
                    ImageSize = entry.SizeOfImage,
                    PeHeaderChecksum = entry.PEHeaderChecksum,
                    VolumeIdLastWriteTime = entry.VolumeIDLastWriteTimestamp.ToStringIso(),
                    FileIdLastWriteTime = entry.FileIDLastWriteTimestamp.ToStringIso(),
                    LinkDate = entry.LinkDate?.ToStringIso(),
                    LastModified = entry.LastModified?.ToStringIso(),
                    LastModifiedStore = entry.LastModifiedStore?.ToStringIso(),
                    Created = entry.Created?.ToStringIso()
                };

                return result;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} file entry (old) failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }
    }
}
