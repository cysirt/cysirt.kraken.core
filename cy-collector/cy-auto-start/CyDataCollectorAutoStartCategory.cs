namespace cysirt.kraken.core
{
    /// <summary>
    /// How a registry value of an auto-start location is interpreted.
    /// </summary>
    internal enum CyDataCollectorAutoStartValueKind
    {
        /// <summary>A command line (Run keys, Winlogon Shell).</summary>
        Command,

        /// <summary>Comma separated command lines (Winlogon Userinit, rdpwd StartupPrograms).</summary>
        CommandList,

        /// <summary>A module name or path (print monitors, codecs).</summary>
        Module,

        /// <summary>Comma or space separated module names (AppInit_DLLs, LSA security providers).</summary>
        ModuleList,

        /// <summary>The value data is a COM class id.</summary>
        Clsid,

        /// <summary>The value name is a COM class id.</summary>
        ClsidInName
    }

    /// <summary>
    /// An Autoruns category with its locations.
    /// </summary>
    internal abstract class CyDataCollectorAutoStartCategory
    {
        private const string AutorunsDisabled = "AutorunsDisabled";
        private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

        /// <summary>Name as used by Autoruns, e.g. "Logon".</summary>
        public abstract string Name { get; }

        public abstract void Collect(CyDataCollectorAutoStartContext context);

        /// <summary>
        /// The path and, on 64 bit Windows, its 32 bit view (Software\Wow6432Node\...).
        /// </summary>
        protected static IEnumerable<(string Path, bool Wow64)> WithWow64(CyDataCollectorAutoStartContext context, string path)
        {
            yield return (path, false);

            if (context.Is64BitOperatingSystem && path.StartsWith(@"Software\", StringComparison.OrdinalIgnoreCase))
            {
                yield return (@"Software\Wow6432Node\" + path[@"Software\".Length..], true);
            }
        }

        /// <summary>
        /// Collects the values of a key, those that Autoruns moved to the "AutorunsDisabled" subkey as disabled.
        /// </summary>
        /// <param name="valueNames">Null for all values.</param>
        /// <param name="startupApproved">StartupApproved subkey ("Run", "Run32") with the entries disabled in Task Manager.</param>
        /// <param name="wow64">32 bit view: System32 paths refer to SysWOW64.</param>
        protected void CollectValues(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string keyPath, CyDataCollectorAutoStartValueKind kind, string[]? valueNames = null, string? startupApproved = null, bool wow64 = false)
        {
            using var key = hive?.Open(keyPath);

            if (key == null)
            {
                return;
            }

            CollectValues(context, key, hive!, user, kind, valueNames, startupApproved, wow64, enabled: true);

            using var disabledKey = key.OpenSubKey(AutorunsDisabled);

            if (disabledKey != null)
            {
                CollectValues(context, disabledKey, hive!, user, kind, valueNames, null, wow64, enabled: false);
            }
        }

        /// <summary>
        /// Collects one value of each subkey (e.g. IFEO "Debugger"), named by the subkey.
        /// </summary>
        protected void CollectSubKeyValues(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string keyPath, string valueName, CyDataCollectorAutoStartValueKind kind, bool wow64 = false)
        {
            using var key = hive?.Open(keyPath);

            if (key == null)
            {
                return;
            }

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                CyCancellation.ThrowIfRequested();

                using var subKey = key.OpenSubKey(subKeyName);

                if (subKey?.GetValue(valueName) is not { } value)
                {
                    continue;
                }

                foreach (var (entry, launchString, imagePath) in Interpret(context, user, subKeyName, value, kind, wow64))
                {
                    context.Add(Name, subKey.Path, entry, launchString, imagePath, true, subKey.LastWriteTime, user);
                }
            }
        }

        /// <summary>
        /// Collects subkeys of COM classes: the class id is the subkey name or its value <paramref name="clsidValueName"/>
        /// (default value if null). Classes that are not registered are skipped, nothing would be loaded.
        /// </summary>
        protected void CollectSubKeyClsids(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string keyPath, bool wow64 = false, string? clsidValueName = null)
        {
            using var key = hive?.Open(keyPath);

            if (key == null)
            {
                return;
            }

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                CyCancellation.ThrowIfRequested();

                using var subKey = key.OpenSubKey(subKeyName);

                if (subKey == null)
                {
                    continue;
                }

                var clsid = CyDataCollectorAutoStartContext.IsClsid(subKeyName) ? subKeyName : subKey.GetValue(clsidValueName) as string;

                if (!CyDataCollectorAutoStartContext.IsClsid(clsid))
                {
                    continue;
                }

                var (launchString, imagePath) = context.ResolveClsid(clsid, user, wow64);

                if (launchString != null)
                {
                    context.Add(Name, key.Path, subKeyName.Trim(), launchString, imagePath, true, subKey.LastWriteTime, user);
                }
            }
        }

        /// <summary>
        /// Enabled according to StartupApproved (Task Manager): the lowest bit of the first byte means disabled.
        /// </summary>
        protected static bool IsStartupApproved(CyRegistryHive hive, string startupApproved, string entry)
        {
            using var key = hive.Open(StartupApprovedKey + "\\" + startupApproved);

            return key?.GetValue(entry) is not byte[] { Length: > 0 } data || (data[0] & 1) == 0;
        }

        private void CollectValues(CyDataCollectorAutoStartContext context, ICyRegistryKey key, CyRegistryHive hive, CyUserProfile? user, CyDataCollectorAutoStartValueKind kind, string[]? valueNames, string? startupApproved, bool wow64, bool enabled)
        {
            var timestamp = key.LastWriteTime;

            foreach (var valueName in valueNames ?? key.GetValueNames())
            {
                CyCancellation.ThrowIfRequested();

                if (key.GetValue(valueName) is not { } value)
                {
                    continue;
                }

                var entryEnabled = enabled && (startupApproved == null || IsStartupApproved(hive, startupApproved, valueName));

                foreach (var (entry, launchString, imagePath) in Interpret(context, user, valueName, value, kind, wow64))
                {
                    context.Add(Name, key.Path, entry, launchString, imagePath, entryEnabled, timestamp, user);
                }
            }
        }

        private static IEnumerable<(string Entry, string LaunchString, string? ImagePath)> Interpret(CyDataCollectorAutoStartContext context, CyUserProfile? user, string name, object value, CyDataCollectorAutoStartValueKind kind, bool wow64)
        {
            if (kind == CyDataCollectorAutoStartValueKind.ClsidInName)
            {
                if (CyDataCollectorAutoStartContext.IsClsid(name) && context.ResolveClsid(name, user, wow64) is ({ } clsidLaunchString, var clsidImagePath))
                {
                    yield return (name, clsidLaunchString, clsidImagePath);
                }

                yield break;
            }

            // One entry per string, named by the string (e.g. BootExecute)
            var isMultiString = value is string[];

            var variables = user?.Variables;

            var items = value switch
            {
                string text => [text],
                string[] texts => texts,
                _ => []
            };

            foreach (var item in items.Select(text => text.Trim()).Where(text => text.Length > 0))
            {
                switch (kind)
                {
                    case CyDataCollectorAutoStartValueKind.Command:
                        yield return (isMultiString ? item : name, item, MapImage(context, CyExecutablePath.FromLaunchString(item, variables), wow64));
                        break;

                    case CyDataCollectorAutoStartValueKind.CommandList:
                        foreach (var command in item.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            yield return (name, command, MapImage(context, CyExecutablePath.FromLaunchString(command, variables), wow64));
                        }
                        break;

                    case CyDataCollectorAutoStartValueKind.Module:
                        if (TrimModuleName(item) is { } module)
                        {
                            yield return (isMultiString ? module : name, item, MapImage(context, CyExecutablePath.FromModuleName(module, variables), wow64));
                        }
                        break;

                    case CyDataCollectorAutoStartValueKind.ModuleList:
                        foreach (var listItem in item.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            if (TrimModuleName(listItem) is { } listModule)
                            {
                                yield return (listModule, listModule, MapImage(context, CyExecutablePath.FromModuleName(listModule, variables), wow64));
                            }
                        }
                        break;

                    case CyDataCollectorAutoStartValueKind.Clsid:
                        if (CyDataCollectorAutoStartContext.IsClsid(item) && context.ResolveClsid(item, user, wow64) is ({ } launchString, var imagePath))
                        {
                            yield return (name, launchString, imagePath);
                        }
                        break;
                }
            }
        }

        private static string? MapImage(CyDataCollectorAutoStartContext context, string? imagePath, bool wow64) => wow64 ? context.ToWow64(imagePath) : imagePath;

        // Null for empty names, e.g. LSA "Security Packages" = "\"\""
        private static string? TrimModuleName(string moduleName)
        {
            var trimmed = moduleName.Trim().Trim('"').Trim();

            return trimmed.Length > 0 ? trimmed : null;
        }
    }
}
