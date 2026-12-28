namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Office": Office add-ins (COM and VSTO) and the "Office test" DLL loaded by every Office application.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartOffice : CyDataCollectorAutoStartCategory
    {
        private const string Office = @"Software\Microsoft\Office";

        public override string Name => "Office";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var wow64 in context.Is64BitOperatingSystem ? new[] { false, true } : [false])
            {
                var office = wow64 ? @"Software\Wow6432Node\Microsoft\Office" : Office;

                CollectAddIns(context, context.Machine, null, office, wow64);
                CollectValues(context, context.Machine, null, $@"{office} test\Special\Perf", CyDataCollectorAutoStartValueKind.Module, [string.Empty]);
            }

            foreach (var user in context.Users)
            {
                CollectAddIns(context, user.Hive, user, Office, false);
                CollectValues(context, user.Hive, user, $@"{Office} test\Special\Perf", CyDataCollectorAutoStartValueKind.Module, [string.Empty]);
            }
        }

        /// <summary>
        /// Add-ins: Office\&lt;application&gt;\Addins\&lt;ProgID&gt;; "LoadBehavior" bit 0 means loaded, "Manifest" is the VSTO manifest.
        /// </summary>
        private void CollectAddIns(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string office, bool wow64)
        {
            using var officeKey = hive?.Open(office);

            foreach (var application in officeKey?.GetSubKeyNames() ?? [])
            {
                using var addInsKey = officeKey!.OpenSubKey($@"{application}\Addins");

                foreach (var progId in addInsKey?.GetSubKeyNames() ?? [])
                {
                    using var addInKey = addInsKey!.OpenSubKey(progId);

                    if (addInKey == null)
                    {
                        continue;
                    }

                    var enabled = addInKey.GetValue("LoadBehavior") is not int loadBehavior || (loadBehavior & 1) != 0;

                    string? launchString;
                    string? imagePath;

                    if (addInKey.GetValue("Manifest") is string manifest && manifest.Trim().Length > 0)
                    {
                        // e.g. "file:///C:/Program Files/Vendor/AddIn.vsto|vstolocal"
                        launchString = manifest;
                        imagePath = ManifestToPath(manifest, user?.Variables);
                    }
                    else
                    {
                        (launchString, imagePath) = context.ResolveProgId(progId, user, wow64);
                    }

                    context.Add(Name, addInsKey.Path, progId, launchString ?? progId, imagePath, enabled, addInKey.LastWriteTime, user);
                }
            }
        }

        private static string? ManifestToPath(string manifest, IReadOnlyDictionary<string, string>? variables)
        {
            var path = manifest.Split('|')[0].Trim();

            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                return uri.LocalPath;
            }

            return CyExecutablePath.FromModuleName(path, variables);
        }
    }
}
