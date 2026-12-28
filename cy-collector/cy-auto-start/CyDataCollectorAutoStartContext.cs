using Microsoft.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// State of one auto-start collection.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartContext : IDisposable
    {
        private readonly List<ICyDataAutoStartEntry> _entries = [];
        private readonly string _systemX86Directory = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);

        public CyDataCollectorAutoStartContext(ICyCoreConfiguration configuration)
        {
            Configuration = configuration;
            Machine = CyRegistryHive.Live("HKLM", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default));
            Users = CyUserProfile.OpenAll(Machine, "Auto-start entries", openClassesHive: true);
        }

        public ICyCoreConfiguration Configuration { get; }

        /// <summary>HKEY_LOCAL_MACHINE.</summary>
        public CyRegistryHive Machine { get; }

        /// <summary>All user profiles, logged on or not.</summary>
        public IReadOnlyList<CyUserProfile> Users { get; }

        /// <summary>The 32 bit registry views (Wow6432Node) are collected as well.</summary>
        public bool Is64BitOperatingSystem { get; } = Environment.Is64BitOperatingSystem;

        public IReadOnlyList<ICyDataAutoStartEntry> Entries => _entries;

        /// <param name="sourcePath">File that holds the entry, e.g. a shell link of a startup folder.</param>
        public void Add(string category, string location, string? entry, string? launchString, string? imagePath, bool enabled = true, DateTimeOffset? timestamp = null, CyUserProfile? user = null, string? sourcePath = null)
        {
            var fileObjects = Configuration.HasFileObjects(ICyCoreConfiguration.CollectOption.AutoStart);

            _entries.Add(new CyDataAutoStartEntry
            {
                Category = category,
                Location = location,
                Entry = entry,
                LaunchString = launchString,
                ImagePath = imagePath,
                FileObjectImage = fileObjects ? CyDataCollectorFileSystemObject.Collect(imagePath, Configuration) : null,
                SourcePath = sourcePath,

                // As plain file: the target of a link is the image
                FileObjectSource = fileObjects && sourcePath != null ? CyDataCollectorFile.Collect(sourcePath) : null,
                Enabled = enabled,
                User = user?.Name,
                Timestamp = timestamp?.ToStringIso()
            });
        }

        /// <summary>
        /// Resolves a COM class to InprocServer32 or LocalServer32: the user's registration first (that is how COM hijacking
        /// works), then the 32 bit view if requested, then the machine.
        /// </summary>
        /// <returns>(null, null) if the class is not registered.</returns>
        public (string? LaunchString, string? ImagePath) ResolveClsid(string? clsid, CyUserProfile? user = null, bool wow64 = false)
        {
            if (!IsClsid(clsid))
            {
                return (null, null);
            }

            var classKeys = new List<(CyRegistryHive? Hive, string Path)>();

            if (user?.ClassesHive != null)
            {
                classKeys.Add((user.ClassesHive, $@"CLSID\{clsid}"));
            }

            if (wow64 && Is64BitOperatingSystem)
            {
                classKeys.Add((Machine, $@"SOFTWARE\Classes\Wow6432Node\CLSID\{clsid}"));
            }

            classKeys.Add((Machine, $@"SOFTWARE\Classes\CLSID\{clsid}"));

            foreach (var (hive, path) in classKeys)
            {
                using var classKey = hive?.Open(path);

                if (classKey == null)
                {
                    continue;
                }

                // Paths of the user's own registration refer to the user's profile
                var variables = user != null && hive == user.ClassesHive ? user.Variables : null;

                using (var inprocServer = classKey.OpenSubKey("InprocServer32"))
                {
                    if (inprocServer?.GetValue(null) is string module && module.Length > 0)
                    {
                        var imagePath = CyExecutablePath.FromModuleName(module, variables);

                        return (module, wow64 ? ToWow64(imagePath) : imagePath);
                    }
                }

                using (var localServer = classKey.OpenSubKey("LocalServer32"))
                {
                    if (localServer?.GetValue(null) is string commandLine && commandLine.Length > 0)
                    {
                        var imagePath = CyExecutablePath.FromLaunchString(commandLine, variables);

                        return (commandLine, wow64 ? ToWow64(imagePath) : imagePath);
                    }
                }
            }

            return (null, null);
        }

        /// <summary>
        /// Resolves a programmatic identifier, e.g. Office add-in "Vendor.AddIn".
        /// </summary>
        public (string? LaunchString, string? ImagePath) ResolveProgId(string? progId, CyUserProfile? user = null, bool wow64 = false)
        {
            if (string.IsNullOrWhiteSpace(progId))
            {
                return (null, null);
            }

            foreach (var (hive, path) in new (CyRegistryHive? Hive, string Path)[] { (user?.ClassesHive, $@"{progId}\CLSID"), (Machine, $@"SOFTWARE\Classes\{progId}\CLSID") })
            {
                using var key = hive?.Open(path);

                if (key?.GetValue(null) is string clsid)
                {
                    return ResolveClsid(clsid, user, wow64);
                }
            }

            return (null, null);
        }

        public static bool IsClsid(string? value) => value != null && value.StartsWith('{') && Guid.TryParse(value, out _);

        /// <summary>
        /// Finds the profile of an account by SID, "DOMAIN\User" or "User"; null without profile (e.g. SYSTEM).
        /// </summary>
        public CyUserProfile? FindUser(string? account)
        {
            account = account?.Trim();

            if (string.IsNullOrEmpty(account))
            {
                return null;
            }

            return Users.FirstOrDefault(user => user.Sid.Equals(account, StringComparison.OrdinalIgnoreCase))
                ?? Users.FirstOrDefault(user => user.Name.Equals(account, StringComparison.OrdinalIgnoreCase))
                ?? Users.FirstOrDefault(user => user.Name.EndsWith('\\' + account, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The file a 32 bit process uses: System32 is redirected to SysWOW64.
        /// </summary>
        public string? ToWow64(string? path)
        {
            if (path == null || !Is64BitOperatingSystem || _systemX86Directory.Length == 0)
            {
                return path;
            }

            var systemDirectory = Environment.SystemDirectory + "\\";

            return path.StartsWith(systemDirectory, StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(_systemX86Directory, path[systemDirectory.Length..])
                : path;
        }

        public void Dispose()
        {
            Machine.Dispose();

            foreach (var user in Users)
            {
                user.Dispose();
            }
        }
    }
}
