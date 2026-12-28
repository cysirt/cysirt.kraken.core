namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Codecs": audio/video compression drivers (Drivers32), DirectShow filters and Media Foundation transforms.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartCodecs : CyDataCollectorAutoStartCategory
    {
        /// <summary>DirectShow and Media Foundation categories whose instances are loaded by media applications.</summary>
        private static readonly string[] InstanceCategories =
        [
            "{083863F1-70DE-11d0-BD40-00A0C911CE86}",
            "{AC757296-3522-4E11-9862-C17BE5A1767E}",
            "{7ED96837-96F0-4812-B211-F13C24117ED3}",
            "{ABE3B9A4-257D-4B97-BD1A-294AF496222E}"
        ];

        public override string Name => "Codecs";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\Windows NT\CurrentVersion\Drivers32"))
            {
                CollectValues(context, machine, null, path, CyDataCollectorAutoStartValueKind.Module, wow64: wow64);
            }

            foreach (var wow64 in context.Is64BitOperatingSystem ? new[] { false, true } : [false])
            {
                var classes = wow64 ? @"Software\Classes\Wow6432Node" : @"Software\Classes";

                CollectSubKeyClsids(context, machine, null, $@"{classes}\Filter", wow64);

                foreach (var category in InstanceCategories)
                {
                    CollectSubKeyClsids(context, machine, null, $@"{classes}\CLSID\{category}\Instance", wow64, "CLSID");
                }
            }

            foreach (var user in context.Users)
            {
                CollectValues(context, user.Hive, user, @"Software\Microsoft\Windows NT\CurrentVersion\Drivers32", CyDataCollectorAutoStartValueKind.Module);
                CollectSubKeyClsids(context, user.ClassesHive, user, "Filter");

                foreach (var category in InstanceCategories)
                {
                    CollectSubKeyClsids(context, user.ClassesHive, user, $@"CLSID\{category}\Instance", false, "CLSID");
                }
            }
        }
    }
}
