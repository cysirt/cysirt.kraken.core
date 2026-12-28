using System.Diagnostics;
using Microsoft.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the browser history of all user profiles.
    /// </summary>
    /// <remarks>
    /// The databases are copied, never opened in place; only their content is kept.
    /// </remarks>
    internal class CyDataCollectorBrowserHistory : ICyDataCollector
    {
        private const string DataName = "browser-history";

        // Working copies, relative to the output directory, deleted after reading
        private const string WorkingDirectory = ".browser-history-work";

        private static class Status
        {
            public const string Collected = "Collected";
            public const string AccessDenied = "AccessDenied";
            public const string Error = "Error";
        }

        // ERROR_ACCESS_DENIED of CyFileForensic.OpenRead
        private const int AccessDenied = 5;

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            if (!CySqliteDatabase.IsAvailable)
            {
                CyLog.Warning($"Collection of {DataName} data failed, the SQLite library of Windows (winsqlite3.dll, Windows 10 and Windows Server 2016 and later) is not available");

                return null;
            }

            if (string.IsNullOrWhiteSpace(coreConfiguration.OutputDirectory))
            {
                CyLog.Warning($"Collection of {DataName} data failed, no output directory for the working copies of the databases");

                return null;
            }

            var timer = Stopwatch.StartNew();

            var workingRoot = Path.Combine(Path.GetFullPath(coreConfiguration.OutputDirectory), WorkingDirectory);
            var since = coreConfiguration.BrowserHistoryDays is { } days ? DateTimeOffset.UtcNow.AddDays(-days) : (DateTimeOffset?)null;

            var resultCollection = new List<ICyDataBrowserHistory>();

            try
            {
                using var machine = CyRegistryHive.Live("HKLM", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default));

                // The hives only for the user's folders (e.g. redirected application data)
                var users = CyUserProfile.OpenAll(machine, "Browser history", openClassesHive: false);

                try
                {
                    foreach (var user in users)
                    {
                        resultCollection.AddRange(Collect(user, workingRoot, since, coreConfiguration));
                    }
                }
                finally
                {
                    foreach (var user in users)
                    {
                        CyCancellation.ThrowIfRequested();

                        user.Dispose();
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }
            finally
            {
                DeleteDirectory(workingRoot);
            }

            var container = new CyDataContainer<List<ICyDataBrowserHistory>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\", profiles: {resultCollection.Count}, " +
                              $"visits: {resultCollection.Sum(item => item.Visits?.Length ?? 0)}, downloads: {resultCollection.Sum(item => item.Downloads?.Length ?? 0)})");

            return container;
        }

        private static List<ICyDataBrowserHistory> Collect(CyUserProfile user, string workingRoot, DateTimeOffset? since, ICyCoreConfiguration coreConfiguration)
        {
            var resultCollection = new List<ICyDataBrowserHistory>();

            if (user.ProfilePath == null || user.Variables == null || !IsAccessible(user))
            {
                return resultCollection;
            }

            foreach (var browser in CyDataCollectorBrowserHistoryCatalog.Browsers)
            {
                if (!user.Variables.TryGetValue(browser.Variable, out var baseFolder))
                {
                    continue;
                }

                var browserFolder = Path.Combine(baseFolder, browser.Path);

                List<(string Folder, string? Name, string Database)> profiles;

                try
                {
                    profiles = browser.Engine == CyDataCollectorBrowserHistoryEngine.Chromium
                        ? CyDataCollectorBrowserHistoryChromium.FindProfiles(browserFolder)
                        : CyDataCollectorBrowserHistoryFirefox.FindProfiles(browserFolder);
                }
                catch (Exception e) when (e is UnauthorizedAccessException or IOException)
                {
                    CyLog.Information($"Profiles of browser \"{browser.Name}\" of user \"{user.Name}\" in \"{browserFolder}\" not accessible (reason: \"{e.ToMessage()}\")");

                    continue;
                }

                foreach (var (folder, name, database) in profiles)
                {
                    CyCancellation.ThrowIfRequested();

                    resultCollection.Add(Collect(user, browser, folder, name, database, workingRoot, since, coreConfiguration));
                }
            }

            return resultCollection;
        }

        private static CyDataBrowserHistory Collect(CyUserProfile user, CyDataCollectorBrowserHistoryBrowser browser, string folder, string? name, string databaseFile,
                                                    string workingRoot, DateTimeOffset? since, ICyCoreConfiguration coreConfiguration)
        {
            var profile = Path.GetFileName(folder);

            var history = new CyDataBrowserHistory
            {
                Browser = browser.Name,
                Engine = browser.Engine.ToString(),
                User = user.Name,
                Profile = profile,
                ProfileName = name,
                ProfilePath = folder,
                DatabaseFile = databaseFile
            };

            try
            {
                using (var database = CyDataCollectorBrowserHistoryDatabase.Copy(databaseFile, workingRoot))
                {
                    using var sqlite = CySqliteDatabase.Open(database.WorkingFile);

                    if (browser.Engine == CyDataCollectorBrowserHistoryEngine.Chromium)
                    {
                        CyDataCollectorBrowserHistoryChromium.Read(sqlite, since, history);
                    }
                    else
                    {
                        CyDataCollectorBrowserHistoryFirefox.Read(sqlite, since, history);
                    }
                }

                // Visits are in the order of time
                history.OldestVisitTime = history.Visits?.FirstOrDefault(visit => visit.VisitTime != null)?.VisitTime;
                history.NewestVisitTime = history.Visits?.LastOrDefault(visit => visit.VisitTime != null)?.VisitTime;

                // The downloaded files and their Mark of the Web
                if (coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.BrowserHistory))
                {
                    foreach (var download in history.Downloads?.OfType<CyDataBrowserHistoryDownload>() ?? [])
                    {
                        CollectDownloadedFile(download, coreConfiguration);
                    }
                }

                history.Status = Status.Collected;

                CyLog.Information($"Collected history of browser \"{browser.Name}\" profile \"{profile}\" of user \"{user.Name}\" " +
                                  $"(urls: {history.Urls?.Length ?? 0}, visits: {history.Visits?.Length ?? 0}, downloads: {history.Downloads?.Length ?? 0})");
            }
            catch (Exception e) when (e is UnauthorizedAccessException || (e is IOException { HResult: AccessDenied }))
            {
                history.Status = Status.AccessDenied;
                history.StatusReason = e.ToMessage();

                CyLog.Information($"History of browser \"{browser.Name}\" profile \"{profile}\" of user \"{user.Name}\" not accessible, administrative permissions required");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                history.Status = Status.Error;
                history.StatusReason = e.ToMessage();

                CyLog.Warning($"Collection of the history of browser \"{browser.Name}\" profile \"{profile}\" of user \"{user.Name}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return history;
        }

        private static void CollectDownloadedFile(CyDataBrowserHistoryDownload download, ICyCoreConfiguration coreConfiguration)
        {
            download.FileObject = CyDataCollectorFileSystemObject.Collect(download.TargetPath, coreConfiguration);

            // Not for network paths, the file object is null for them
            if (download.FileObject != null)
            {
                download.ZoneIdentifier = ReadZoneIdentifier(download.TargetPath!);
            }
        }

        // Mark of the Web: alternate data stream "Zone.Identifier"
        private static CyDataZoneIdentifier? ReadZoneIdentifier(string fileName)
        {
            try
            {
                using var stream = CyFileForensic.OpenRead(fileName + ":Zone.Identifier");
                using var reader = new StreamReader(stream);

                var zoneIdentifier = new CyDataZoneIdentifier();

                for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
                {
                    var separator = line.IndexOf('=');

                    if (separator <= 0)
                    {
                        continue;
                    }

                    var value = line[(separator + 1)..].Trim();

                    switch (line[..separator].Trim().ToUpperInvariant())
                    {
                        case "ZONEID" when int.TryParse(value, out var zoneId):
                            zoneIdentifier.ZoneId = zoneId;
                            zoneIdentifier.Zone = GetZone(zoneId);
                            break;

                        case "REFERRERURL":
                            zoneIdentifier.ReferrerUrl = value;
                            break;

                        case "HOSTURL":
                            zoneIdentifier.HostUrl = value;
                            break;
                    }
                }

                return zoneIdentifier;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // No Mark of the Web or not readable
                return null;
            }
        }

        private static string? GetZone(int zoneId) => zoneId switch
        {
            0 => "LocalMachine",
            1 => "Intranet",
            2 => "Trusted",
            3 => "Internet",
            4 => "Restricted",
            _ => null
        };

        // Without elevation only the own profile
        private static bool IsAccessible(CyUserProfile user)
        {
            try
            {
                return Directory.Exists(user.ProfilePath) && Directory.EnumerateFileSystemEntries(user.ProfilePath!).Any();
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                CyLog.Information($"Browser history of user \"{user.Name}\" in \"{user.ProfilePath}\" not accessible, administrative permissions required");

                return false;
            }
        }

        private static void DeleteDirectory(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Deletion of \"{directory}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }
    }
}
