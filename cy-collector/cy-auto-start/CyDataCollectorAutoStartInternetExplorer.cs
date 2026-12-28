namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Internet Explorer": browser helper objects, toolbars, explorer bars, extensions, URL search hooks.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartInternetExplorer : CyDataCollectorAutoStartCategory
    {
        public override string Name => "Internet Explorer";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            foreach (var wow64 in context.Is64BitOperatingSystem ? new[] { false, true } : [false])
            {
                var software = wow64 ? @"Software\Wow6432Node" : "Software";

                CollectSubKeyClsids(context, machine, null, $@"{software}\Microsoft\Windows\CurrentVersion\Explorer\Browser Helper Objects", wow64);
                CollectValues(context, machine, null, $@"{software}\Microsoft\Internet Explorer\Toolbar", CyDataCollectorAutoStartValueKind.ClsidInName, wow64: wow64);
                CollectSubKeyClsids(context, machine, null, $@"{software}\Microsoft\Internet Explorer\Explorer Bars", wow64);
                CollectExtensions(context, machine, null, $@"{software}\Microsoft\Internet Explorer\Extensions", wow64);
            }

            foreach (var user in context.Users)
            {
                CollectValues(context, user.Hive, user, @"Software\Microsoft\Internet Explorer\UrlSearchHooks", CyDataCollectorAutoStartValueKind.ClsidInName);
                CollectValues(context, user.Hive, user, @"Software\Microsoft\Internet Explorer\Toolbar\WebBrowser", CyDataCollectorAutoStartValueKind.ClsidInName);
                CollectSubKeyClsids(context, user.Hive, user, @"Software\Microsoft\Internet Explorer\Explorer Bars");
                CollectExtensions(context, user.Hive, user, @"Software\Microsoft\Internet Explorer\Extensions", false);
            }
        }

        /// <summary>
        /// Extensions: subkeys with a COM class ("ClsidExtension") or a program to run ("Exec", "Script").
        /// </summary>
        private void CollectExtensions(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string path, bool wow64)
        {
            CollectSubKeyValues(context, hive, user, path, "ClsidExtension", CyDataCollectorAutoStartValueKind.Clsid, wow64);
            CollectSubKeyValues(context, hive, user, path, "Exec", CyDataCollectorAutoStartValueKind.Command, wow64);
            CollectSubKeyValues(context, hive, user, path, "Script", CyDataCollectorAutoStartValueKind.Command, wow64);
        }
    }
}
