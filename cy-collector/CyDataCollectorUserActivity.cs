using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects what the users did: started programs, Run dialog, Explorer address bar, recent files, Remote Desktop targets
    /// and the PowerShell history.
    /// </summary>
    internal class CyDataCollectorUserActivity : ICyDataCollector
    {
        private const string DataName = "user-activity";

        private const string ExplorerKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
        private const string RemoteDesktopKey = @"Software\Microsoft\Terminal Server Client";

        // Since Windows 10 1809 below "State"
        private static readonly string[] BackgroundActivityKeys =
        [
            @"SYSTEM\CurrentControlSet\Services\bam\State\UserSettings",
            @"SYSTEM\CurrentControlSet\Services\bam\UserSettings"
        ];

        private static class Status
        {
            public const string Collected = "Collected";
            public const string AccessDenied = "AccessDenied";
        }

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataUserActivity>();

            try
            {
                using var machine = CyRegistryHive.Live("HKLM", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default));

                var backgroundActivity = CollectBackgroundActivity(machine);
                var users = CyUserProfile.OpenAll(machine, "User activity", openClassesHive: false);

                try
                {
                    foreach (var user in users)
                    {
                        CyCancellation.ThrowIfRequested();

                        backgroundActivity.Remove(user.Sid, out var programs);

                        resultCollection.Add(Collect(user, programs ?? []));
                    }
                }
                finally
                {
                    users.ForEach(user => user.Dispose());
                }

                // Accounts without profile, e.g. of the window manager
                resultCollection.AddRange(backgroundActivity.Select(item => new CyDataUserActivity
                {
                    User = item.Key,
                    Sid = item.Key,
                    Status = Status.Collected,
                    Programs = ToArray(item.Value)
                }));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var denied = resultCollection.Count(item => item.Status == Status.AccessDenied);

            if (denied > 0)
            {
                CyLog.Warning($"Activity of {denied} of {resultCollection.Count} users not completely accessible, administrative privileges required");
            }

            if (coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.UserActivity))
            {
                CollectFileObjects(resultCollection, coreConfiguration);
            }

            var container = new CyDataContainer<List<ICyDataUserActivity>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (users: {resultCollection.Count}, programs: {resultCollection.Sum(item => item.Programs?.Length ?? 0)}, " +
                              $"recent files: {resultCollection.Sum(item => item.RecentFiles?.Length ?? 0)}, " +
                              $"PowerShell commands: {resultCollection.Sum(item => item.PowerShellHistory?.Sum(history => history.Commands?.Length ?? 0) ?? 0)}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static CyDataUserActivity Collect(CyUserProfile user, List<ICyDataUserActivityProgram> backgroundActivity)
        {
            var activity = new CyDataUserActivity
            {
                User = user.Name,
                Sid = user.Sid,
                ProfilePath = user.ProfilePath,
                Status = Status.Collected
            };

            var programs = new List<ICyDataUserActivityProgram>();
            var recentFiles = new List<ICyDataUserActivityFile>();

            if (user.Hive is { } hive)
            {
                CollectPart(user, "UserAssist", () => programs.AddRange(CyUserAssist.Read(user)));
                CollectPart(user, "Run dialog", () => activity.RunCommands = ToArray(ReadRunCommands(hive)));
                CollectPart(user, "typed paths", () => activity.TypedPaths = ToArray(ReadTypedPaths(hive)));
                CollectPart(user, "recent documents", () => recentFiles.AddRange(ReadRecentDocuments(hive)));
                CollectPart(user, "Remote Desktop targets", () => activity.RemoteDesktopTargets = ToArray(ReadRemoteDesktopTargets(hive)));
            }
            else
            {
                activity.Status = Status.AccessDenied;
            }

            programs.AddRange(backgroundActivity);

            if (user.Variables?.GetValueOrDefault("APPDATA") is { } applicationData && !CyFileForensic.IsNetworkPath(applicationData))
            {
                try
                {
                    CollectPart(user, "recent files", () => recentFiles.InsertRange(0, ReadRecentFolder(Path.Combine(applicationData, @"Microsoft\Windows\Recent"), user)));
                    CollectPart(user, "PowerShell history", () => activity.PowerShellHistory = ToArray(ReadPowerShellHistory(Path.Combine(applicationData, @"Microsoft\Windows\PowerShell\PSReadLine"))));
                }
                catch (UnauthorizedAccessException)
                {
                    activity.Status = Status.AccessDenied;
                }
            }

            activity.Programs = ToArray(programs);
            activity.RecentFiles = ToArray(recentFiles);

            return activity;
        }

        // A failed part does not prevent the others, access errors are for the caller
        private static void CollectPart(CyUserProfile user, string name, Action collect)
        {
            CyCancellation.ThrowIfRequested();

            try
            {
                collect();
            }
            catch (Exception e) when (e is not (OperationCanceledException or UnauthorizedAccessException))
            {
                CyLog.Warning($"Collection of the {name} of user \"{user.Name}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }

        // Programs and opened files that still exist
        private static void CollectFileObjects(List<ICyDataUserActivity> activities, ICyCoreConfiguration coreConfiguration)
        {
            foreach (var activity in activities)
            {
                foreach (var program in activity.Programs?.OfType<CyDataUserActivityProgram>() ?? [])
                {
                    // App ids have no path
                    program.FileObject = Path.IsPathFullyQualified(program.Path ?? string.Empty) ? CyDataCollectorFileSystemObject.Collect(program.Path, coreConfiguration) : null;
                }

                foreach (var file in activity.RecentFiles?.OfType<CyDataUserActivityFile>() ?? [])
                {
                    file.FileObject = Path.IsPathFullyQualified(file.TargetPath ?? string.Empty) ? CyDataCollectorFileSystemObject.Collect(file.TargetPath, coreConfiguration) : null;
                }
            }
        }

        /// <returns>Programs by the SID of the user.</returns>
        private static Dictionary<string, List<ICyDataUserActivityProgram>> CollectBackgroundActivity(CyRegistryHive machine)
        {
            var programs = new Dictionary<string, List<ICyDataUserActivityProgram>>(StringComparer.OrdinalIgnoreCase);

            foreach (var path in BackgroundActivityKeys)
            {
                using var key = machine.Open(path);

                foreach (var sid in key?.GetSubKeyNames() ?? [])
                {
                    using var userKey = key!.OpenSubKey(sid);

                    foreach (var name in userKey?.GetValueNames() ?? [])
                    {
                        // Last run as FILETIME, followed by further data; other values are numbers
                        if (userKey!.GetValue(name) is not byte[] { Length: >= 8 } data)
                        {
                            continue;
                        }

                        if (!programs.TryGetValue(sid, out var list))
                        {
                            programs[sid] = list = [];
                        }

                        list.Add(new CyDataUserActivityProgram
                        {
                            Source = "BackgroundActivityModerator",
                            Path = CyFileForensic.FromNativePath(name),
                            LastRunTime = ToTime(BinaryPrimitives.ReadInt64LittleEndian(data))
                        });
                    }
                }
            }

            return programs;
        }

        // Values "a", "b", ... with "command\1", "MRUList" is their order
        private static List<ICyDataUserActivityEntry> ReadRunCommands(CyRegistryHive hive)
        {
            using var key = hive.Open($@"{ExplorerKey}\RunMRU");

            var order = key?.GetValue("MRUList") as string ?? string.Empty;

            return ToEntries(order.Select(name => key!.GetValue(name.ToString()) as string)
                .Select(command => command?.EndsWith(@"\1", StringComparison.Ordinal) == true ? command[..^2] : command), key?.LastWriteTime);
        }

        // "url1" is the newest
        private static List<ICyDataUserActivityEntry> ReadTypedPaths(CyRegistryHive hive)
        {
            using var key = hive.Open($@"{ExplorerKey}\TypedPaths");

            var names = (key?.GetValueNames() ?? [])
                .Where(name => name.StartsWith("url", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(3), out _))
                .OrderBy(name => int.Parse(name.AsSpan(3), System.Globalization.CultureInfo.InvariantCulture));

            return ToEntries(names.Select(name => key!.GetValue(name) as string), key?.LastWriteTime);
        }

        // The key was written for the newest entry
        private static List<ICyDataUserActivityEntry> ToEntries(IEnumerable<string?> values, DateTimeOffset? lastWriteTime)
        {
            var entries = new List<ICyDataUserActivityEntry>();

            foreach (var value in values)
            {
                if (!string.IsNullOrEmpty(value))
                {
                    entries.Add(new CyDataUserActivityEntry { Value = value, Time = entries.Count == 0 ? lastWriteTime?.ToStringIso() : null });
                }
            }

            return entries;
        }

        // Newest first; the time is only known for the newest file of all and of every extension (subkeys)
        private static List<ICyDataUserActivityFile> ReadRecentDocuments(CyRegistryHive hive)
        {
            using var key = hive.Open($@"{ExplorerKey}\RecentDocs");

            if (key == null)
            {
                return [];
            }

            var times = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

            foreach (var extension in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(extension);

                if (subKey?.LastWriteTime is { } time && ReadRecentDocumentNames(subKey).FirstOrDefault() is { } newest)
                {
                    times[newest] = times.TryGetValue(newest, out var known) && known > time ? known : time;
                }
            }

            var files = new List<ICyDataUserActivityFile>();

            foreach (var name in ReadRecentDocumentNames(key))
            {
                var time = files.Count == 0 && key.LastWriteTime is { } lastWriteTime ? lastWriteTime : times.TryGetValue(name, out var known) ? known : (DateTimeOffset?)null;

                files.Add(new CyDataUserActivityFile { Source = "RecentDocs", Name = name, LastOpenTime = time?.ToStringIso() });
            }

            return files;
        }

        // "MRUListEx": value names as 32 bit numbers, ends with -1; the values start with the file name
        private static IEnumerable<string> ReadRecentDocumentNames(ICyRegistryKey key)
        {
            if (key.GetValue("MRUListEx") is not byte[] order)
            {
                yield break;
            }

            for (int offset = 0; offset + 4 <= order.Length; offset += 4)
            {
                var number = BinaryPrimitives.ReadInt32LittleEndian(order.AsSpan(offset));

                if (number < 0)
                {
                    yield break;
                }

                if (key.GetValue(number.ToString(System.Globalization.CultureInfo.InvariantCulture)) is byte[] data &&
                    Encoding.Unicode.GetString(data).Split('\0')[0] is { Length: > 0 } name)
                {
                    yield return name;
                }
            }
        }

        // One link per file, created when it was opened first and written when it was opened last
        private static List<ICyDataUserActivityFile> ReadRecentFolder(string folder, CyUserProfile user)
        {
            var files = new List<ICyDataUserActivityFile>();

            if (!DirectoryExists(folder))
            {
                return files;
            }

            foreach (var link in Directory.EnumerateFiles(folder, "*.lnk"))
            {
                CyCancellation.ThrowIfRequested();

                var times = CyFileForensic.GetTimes(link);

                var file = new CyDataUserActivityFile
                {
                    Source = "Recent",
                    Name = Path.GetFileNameWithoutExtension(link),
                    FirstOpenTime = times.CreationTime.ToStringIso(),
                    LastOpenTime = times.LastWriteTime.ToStringIso()
                };

                try
                {
                    file.TargetPath = CyLnkResolver.GetTargetPath(link, user.Variables);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Reading the target of link \"{link}\" failed (reason: \"{e.ToMessage()}\")");
                }

                files.Add(file);
            }

            return [.. files.OrderByDescending(file => file.LastOpenTime, StringComparer.Ordinal)];
        }

        private static List<ICyDataUserActivityRemoteDesktop> ReadRemoteDesktopTargets(CyRegistryHive hive)
        {
            var targets = new List<ICyDataUserActivityRemoteDesktop>();

            using (var servers = hive.Open($@"{RemoteDesktopKey}\Servers"))
            {
                foreach (var host in servers?.GetSubKeyNames() ?? [])
                {
                    using var server = servers!.OpenSubKey(host);

                    targets.Add(new CyDataUserActivityRemoteDesktop
                    {
                        Host = host,
                        UserName = server?.GetValue("UsernameHint") as string,
                        Time = server?.LastWriteTime?.ToStringIso()
                    });
                }
            }

            // "MRU0", "MRU1", ...: typed host names
            using var recent = hive.Open($@"{RemoteDesktopKey}\Default");

            foreach (var name in recent?.GetValueNames() ?? [])
            {
                if (name.StartsWith("MRU", StringComparison.OrdinalIgnoreCase) && recent!.GetValue(name) is string { Length: > 0 } host &&
                    !targets.Any(target => string.Equals(target.Host, host, StringComparison.OrdinalIgnoreCase)))
                {
                    targets.Add(new CyDataUserActivityRemoteDesktop { Host = host });
                }
            }

            return targets;
        }

        // One file per host application, e.g. "ConsoleHost_history.txt"
        private static List<ICyDataUserActivityPowerShell> ReadPowerShellHistory(string folder)
        {
            var histories = new List<ICyDataUserActivityPowerShell>();

            if (!DirectoryExists(folder))
            {
                return histories;
            }

            foreach (var fileName in Directory.EnumerateFiles(folder, "*_history.txt"))
            {
                CyCancellation.ThrowIfRequested();

                var times = CyFileForensic.GetTimes(fileName);

                histories.Add(new CyDataUserActivityPowerShell
                {
                    Path = fileName,
                    FirstCommandTime = times.CreationTime.ToStringIso(),
                    LastCommandTime = times.LastWriteTime.ToStringIso(),
                    Commands = ToArray(ReadPowerShellCommands(fileName))
                });
            }

            return histories;
        }

        // The lines of a multi-line command end with a backtick, except the last
        private static List<ICyDataUserActivityPowerShellCommand> ReadPowerShellCommands(string fileName)
        {
            var commands = new List<ICyDataUserActivityPowerShellCommand>();
            var command = new StringBuilder();
            var start = 0;
            var number = 0;

            void Add()
            {
                if (command.Length > 0)
                {
                    commands.Add(new CyDataUserActivityPowerShellCommand { Line = start, Command = command.ToString() });
                    command.Clear();
                }

                start = 0;
            }

            using var reader = new StreamReader(CyFileForensic.OpenRead(fileName));

            while (reader.ReadLine() is { } line)
            {
                number++;
                start = start == 0 ? number : start;

                if (line.EndsWith('`'))
                {
                    command.Append(line, 0, line.Length - 1).Append('\n');
                    continue;
                }

                command.Append(line);
                Add();
            }

            Add();

            return commands;
        }

        /// <exception cref="UnauthorizedAccessException">The folder is not accessible, Directory.Exists would only return false.</exception>
        private static bool DirectoryExists(string folder)
        {
            try
            {
                return (File.GetAttributes(folder) & FileAttributes.Directory) != 0;
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return false;
            }
        }

        private static string? ToTime(long fileTime) =>
            fileTime > 0 && fileTime < DateTime.MaxValue.ToFileTimeUtc() ? DateTimeOffset.FromFileTime(fileTime).ToStringIso() : null;

        private static T[]? ToArray<T>(List<T> items) => items.Count > 0 ? [.. items] : null;
    }
}
