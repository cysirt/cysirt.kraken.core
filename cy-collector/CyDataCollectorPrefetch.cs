using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;
using Prefetch;
using Windows.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the prefetch files.
    /// </summary>
    internal class CyDataCollectorPrefetch : ICyDataCollector
    {
        private const string DataName = "prefetch";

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

            var resultCollection = new List<ICyDataPrefetch>();

            try
            {
                // Independent of the edition and setting: files remain after disabling the prefetcher
                var enablePrefetcher = GetEnablePrefetcher();

                CyLog.Information($"Prefetcher setting \"EnablePrefetcher\": {DescribeEnablePrefetcher(enablePrefetcher)}");

                string prefetchDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");

                string[] prefetchFiles = [];

                if (Directory.Exists(prefetchDirectory))
                {
                    prefetchFiles = Directory.GetFiles(prefetchDirectory, "*.pf", SearchOption.AllDirectories);

                    CyLog.Information($"Found {prefetchFiles.Length} prefetch files in \"{prefetchDirectory}\"");
                }
                else
                {
                    CyLog.Information($"Directory \"{prefetchDirectory}\" does not exist, no {DataName} data available");
                }

                if (enablePrefetcher == 0 && prefetchFiles.Length > 0)
                {
                    CyLog.Warning($"The prefetcher is disabled, but {prefetchFiles.Length} prefetch files exist (written while the prefetcher was enabled, the setting has been changed since)");
                }

                // Files with a run in the period (of up to the last eight runs)
                var since = coreConfiguration.PrefetchDays is { } days ? DateTimeOffset.UtcNow.AddDays(-days) : (DateTimeOffset?)null;
                var outsidePeriod = 0;
                var fileObjects = coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Prefetch);

                foreach (var item in prefetchFiles)
                {
                    CyCancellation.ThrowIfRequested();

                    try
                    {
                        using var prefetchStream = CyFileForensic.OpenRead(item);

                        var prefetch = PrefetchFile.Open(prefetchStream, item);

                        if (since is { } start && prefetch != null && prefetch.LastRunTimes?.Any(time => time >= start) != true)
                        {
                            outsidePeriod++;

                            continue;
                        }

                        var resultData = new CyDataPrefetch()
                        {
                            FileName = item,
                            FileObject = fileObjects ? CyDataCollectorFileSystemObject.Collect(item, coreConfiguration) : null
                        };

                        if (prefetch != null)
                        {
                            resultData.Entries = Collect(prefetch, coreConfiguration);
                        }

                        resultCollection.Add(resultData);
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        CyLog.Warning($"Collection of {DataName} data for prefetch file \"{item}\" failed (reason: \"{e.ToMessage()}\")");
                    }
                }

                if (since is { } periodStart)
                {
                    CyLog.Information($"Collected {resultCollection.Count} prefetch files with a run since \"{periodStart.ToStringIso()}\" (not in the period: {outsidePeriod})");
                }

                // Missing executables are expected (e.g. deleted attacker tools): one summary instead of an entry per file
                var executables = resultCollection.SelectMany(item => item.Entries ?? []).Where(entry => entry.FileName != null).ToList();
                var missing = executables.Count(entry => entry.FileObjectExecutable == null);

                if (missing > 0 && fileObjects)
                {
                    CyLog.Information($"Executable of {missing} of {executables.Count} prefetch entries not collected (removed since or not accessible)");
                }

                var container = new CyDataContainer<List<ICyDataPrefetch>>
                {
                    Name = DataName,
                    Data = resultCollection.Count > 0 ? resultCollection : null
                };

                timer.Stop();

                CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

                return container;

            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        public static ICyDataPrefetchEntry[]? Collect(IPrefetch prefetch, ICyCoreConfiguration coreConfiguration)
        {
            var resultCollection = new List<ICyDataPrefetchEntry>();

            try
            {
                var header = prefetch.Header;

                var dataPrefetchEntry = new CyDataPrefetchEntry
                {
                    Executable = header.ExecutableFilename,
                    ExecutableSize = header.FileSize,
                    LastRunTimes = [.. prefetch.LastRunTimes.Select(item => item.ToStringIso())],
                    RunCount = prefetch.RunCount,
                    ReferencedFiles = prefetch.Filenames.Count > 0 ? [.. prefetch.Filenames] : null
                };

                var fileObjects = coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Prefetch);

                if (fileObjects)
                {
                    dataPrefetchEntry.FileObjectsReferenced = CollectReferencedFiles(prefetch, coreConfiguration);
                }

                var executable = prefetch.Filenames.FirstOrDefault(item => IsExecutable(item, header.ExecutableFilename));

                if (executable != null)
                {
                    try
                    {
                        var fileNameWin32 = ResolveFileName(executable, prefetch);

                        dataPrefetchEntry.FileName = fileNameWin32 ?? executable;

                        dataPrefetchEntry.FileObjectExecutable = fileObjects ? CyDataCollectorFileSystemObject.Collect(fileNameWin32, coreConfiguration) : null;
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        CyLog.Warning($"Collection of {DataName} item data for file \"{executable}\" failed (reason: \"{e.ToMessage()}\")");
                    }
                }

                resultCollection.Add(dataPrefetchEntry);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} item data failed (reason: \"{e.ToMessage()}\")");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }

        // By the path as recorded, the existing files only
        private static Dictionary<string, ICyDataFileSystemObject>? CollectReferencedFiles(IPrefetch prefetch, ICyCoreConfiguration coreConfiguration)
        {
            var result = new Dictionary<string, ICyDataFileSystemObject>(StringComparer.OrdinalIgnoreCase);

            foreach (var referencedFile in prefetch.Filenames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (CyDataCollectorFileSystemObject.Collect(ResolveFileName(referencedFile, prefetch), coreConfiguration) is { } fileObject)
                {
                    result[referencedFile] = fileObject;
                }
            }

            return result.Count > 0 ? result : null;
        }

        // Null if not set or not readable
        private static int? GetEnablePrefetcher()
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);
                using var key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", false);

                return key?.GetValue("EnablePrefetcher") is int value ? value : null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the prefetcher setting failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static string DescribeEnablePrefetcher(int? enablePrefetcher)
        {
            return enablePrefetcher switch
            {
                null => "not set",
                0 => "0 (disabled)",
                1 => "1 (application launch prefetching)",
                2 => "2 (boot prefetching)",
                3 => "3 (application launch and boot prefetching)",
                _ => $"{enablePrefetcher} (unknown)"
            };
        }

        // The header truncates the name to 29 characters, longer names are matched by their beginning
        private static bool IsExecutable(string referencedFile, string? executable)
        {
            if (string.IsNullOrEmpty(executable))
            {
                return false;
            }

            var fileName = Path.GetFileName(referencedFile);

            return executable.Length >= 29
                ? fileName.StartsWith(executable, StringComparison.OrdinalIgnoreCase)
                : fileName.Equals(executable, StringComparison.OrdinalIgnoreCase);
        }

        private static string? ResolveFileName(string fileName, IPrefetch prefetch)
        {
            try
            {
                var volumeInformation = prefetch.VolumeInformation;

                foreach (var item in volumeInformation)
                {
                    if (fileName.Contains(item.DeviceName))
                    {
                        if (CyCachePrefetchVolume.TryGetValue(item.DeviceName, out string? driveLetter))
                        {
                            return fileName.Replace(item.DeviceName, driveLetter);
                        }
                        else
                        {
                            foreach (var drive in DriveInfo.GetDrives())
                            {
                                if (!PInvoke.GetVolumeInformation(drive.RootDirectory.FullName, default, out uint serialNumber, out _, out _, default))
                                {
                                    continue;
                                }

                                // Without leading zeroes, as stored in the prefetch volume information
                                var volumeSerialNumber = serialNumber.ToString("X", CultureInfo.InvariantCulture);

                                if (volumeSerialNumber.Equals(item.SerialNumber, StringComparison.InvariantCultureIgnoreCase))
                                {
                                    // E.g. "C:"
                                    var deviceId = drive.Name.TrimEnd('\\');

                                    CyCachePrefetchVolume.AddOrUpdate(item.DeviceName, deviceId);

                                    return fileName.Replace(item.DeviceName, deviceId);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Resolving Win32 file name for {DataName} item file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }
    }
}
