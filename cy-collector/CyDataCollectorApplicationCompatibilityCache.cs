using System.Diagnostics;
using Microsoft.Win32;

using cysirt.foundation;

using AppCompatCache;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the entries of the Application Compatibility Cache (ShimCache).
    /// </summary>
    internal class CyDataCollectorApplicationCompatibilityCache : ICyDataCollector
    {
        private const string DataName = "application-compatibility-cache";
        private const string CacheKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\AppCompatCache";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataApplicationCompatibilityCache>();

            try
            {
                var isEmpty = IsEmpty();

                if (isEmpty)
                {
                    CyLog.Information($"The {DataName} has no entries");
                }

                foreach (IAppCompatCache item in isEmpty ? [] : new AppCompatCache.AppCompatCache(string.Empty, -1, false).Caches)
                {
                    List<CacheEntry> cacheEntries = item.Entries;

                    foreach (var itemCacheEntry in cacheEntries)
                    {
                        CyCancellation.ThrowIfRequested();

                        var resultData = Collect(itemCacheEntry, coreConfiguration);

                        if (resultData != null)
                        {
                            resultCollection.Add(resultData);
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            // Programs removed long ago are expected: one summary
            var missing = resultCollection.Count(item => item.FileObject == null);

            if (missing > 0 && coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.ApplicationCompatibilityCache))
            {
                CyLog.Information($"File of {missing} of {resultCollection.Count} entries not collected (removed since or not accessible)");
            }

            var container = new CyDataContainer<List<ICyDataApplicationCompatibilityCache>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (entries: {resultCollection.Count}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        // Without entries, the value is only the header (its size in the first 4 bytes), which the parser rejects
        private static bool IsEmpty()
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);
            using var key = baseKey.OpenSubKey(CacheKey, false);

            return key?.GetValue("AppCompatCache") is byte[] { Length: >= 4 } value && value.Length <= BitConverter.ToInt32(value, 0);
        }

        /// <returns>Null if the collection failed.</returns>
        public static ICyDataApplicationCompatibilityCache? Collect(CacheEntry cacheEntry, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                return new CyDataApplicationCompatibilityCache()
                {
                    LastModified = cacheEntry.LastModifiedTimeUTC?.ToStringIso(),
                    Path = cacheEntry.Path,
                    FileObject = coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.ApplicationCompatibilityCache)
                        ? CyDataCollectorFileSystemObject.Collect(cacheEntry.Path, coreConfiguration)
                        : null
                };
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data for entry {cacheEntry.CacheEntryPosition} failed (path: \"{cacheEntry.Path}\", reason: \"{e.ToMessage()}\")");
            }

            return null;
        }
    }
}
