namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Explorer": shell extensions, shell service objects, execute hooks, icon overlays, protocol handlers, language bar add-ins.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartExplorer : CyDataCollectorAutoStartCategory
    {
        private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
        private const string CurrentVersion = @"Software\Microsoft\Windows\CurrentVersion";

        /// <summary>Classes whose shell extension handlers are loaded by Explorer.</summary>
        private static readonly string[] ShellExClasses = ["*", "AllFilesystemObjects", "Directory", @"Directory\Background", "Drive", "Folder"];

        private static readonly string[] ShellExHandlers = ["ContextMenuHandlers", "PropertySheetHandlers", "DragDropHandlers", "CopyHookHandlers", "ColumnHandlers"];

        public override string Name => "Explorer";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            foreach (var wow64 in context.Is64BitOperatingSystem ? new[] { false, true } : [false])
            {
                var software = wow64 ? @"Software\Wow6432Node" : "Software";
                var explorer = $@"{software}\Microsoft\Windows\CurrentVersion\Explorer";
                var classes = wow64 ? @"Software\Classes\Wow6432Node" : @"Software\Classes";

                CollectValues(context, machine, null, $@"{explorer}\SharedTaskScheduler", CyDataCollectorAutoStartValueKind.ClsidInName, wow64: wow64);
                CollectSubKeyClsids(context, machine, null, $@"{explorer}\ShellServiceObjects", wow64);
                CollectValues(context, machine, null, $@"{explorer}\ShellExecuteHooks", CyDataCollectorAutoStartValueKind.ClsidInName, wow64: wow64);
                CollectValues(context, machine, null, $@"{software}\Microsoft\Windows\CurrentVersion\ShellServiceObjectDelayLoad", CyDataCollectorAutoStartValueKind.Clsid, wow64: wow64);
                CollectSubKeyClsids(context, machine, null, $@"{explorer}\ShellIconOverlayIdentifiers", wow64);

                CollectShellEx(context, machine, null, classes, wow64);
                CollectSubKeyClsids(context, machine, null, $@"{classes}\Protocols\Filter", wow64, "CLSID");
                CollectSubKeyClsids(context, machine, null, $@"{classes}\Protocols\Handler", wow64, "CLSID");
            }

            CollectSubKeyClsids(context, machine, null, @"Software\Microsoft\Ctf\LangBarAddin");

            foreach (var user in context.Users)
            {
                CollectValues(context, user.Hive, user, $@"{Explorer}\SharedTaskScheduler", CyDataCollectorAutoStartValueKind.ClsidInName);
                CollectSubKeyClsids(context, user.Hive, user, $@"{Explorer}\ShellServiceObjects");
                CollectValues(context, user.Hive, user, $@"{Explorer}\ShellExecuteHooks", CyDataCollectorAutoStartValueKind.ClsidInName);
                CollectValues(context, user.Hive, user, $@"{CurrentVersion}\ShellServiceObjectDelayLoad", CyDataCollectorAutoStartValueKind.Clsid);
                CollectSubKeyClsids(context, user.Hive, user, $@"{Explorer}\ShellIconOverlayIdentifiers");
                CollectSubKeyClsids(context, user.Hive, user, @"Software\Microsoft\Ctf\LangBarAddin");
                CollectSubKeyValues(context, user.Hive, user, @"Software\Microsoft\Internet Explorer\Desktop\Components", "Source", CyDataCollectorAutoStartValueKind.Command);

                // User classes hive = HKCU\Software\Classes
                CollectShellEx(context, user.ClassesHive, user, string.Empty, false);
                CollectSubKeyClsids(context, user.ClassesHive, user, @"Protocols\Filter", false, "CLSID");
                CollectSubKeyClsids(context, user.ClassesHive, user, @"Protocols\Handler", false, "CLSID");
            }
        }

        /// <summary>
        /// Shell extension handlers: &lt;class&gt;\ShellEx\&lt;handler type&gt;\&lt;name or CLSID&gt; (default value = CLSID).
        /// </summary>
        private void CollectShellEx(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string classesPath, bool wow64)
        {
            var prefix = classesPath.Length > 0 ? classesPath + "\\" : string.Empty;

            foreach (var shellExClass in ShellExClasses)
            {
                foreach (var handler in ShellExHandlers)
                {
                    CollectSubKeyClsids(context, hive, user, $@"{prefix}{shellExClass}\ShellEx\{handler}", wow64);
                }
            }

            CollectSubKeyClsids(context, hive, user, $@"{prefix}Folder\ShellEx\ExtShellFolderViews", wow64);
        }
    }
}
