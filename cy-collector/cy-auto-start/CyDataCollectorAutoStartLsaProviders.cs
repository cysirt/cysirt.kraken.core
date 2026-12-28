namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "LSA Providers": authentication, notification and security packages loaded by the LSA (lsass.exe).
    /// </summary>
    internal sealed class CyDataCollectorAutoStartLsaProviders : CyDataCollectorAutoStartCategory
    {
        private const string Lsa = @"SYSTEM\CurrentControlSet\Control\Lsa";

        public override string Name => "LSA Providers";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            CollectValues(context, machine, null, @"SYSTEM\CurrentControlSet\Control\SecurityProviders", CyDataCollectorAutoStartValueKind.ModuleList, ["SecurityProviders"]);
            CollectValues(context, machine, null, Lsa, CyDataCollectorAutoStartValueKind.ModuleList, ["Authentication Packages", "Notification Packages", "Security Packages"]);
            CollectValues(context, machine, null, $@"{Lsa}\OSConfig", CyDataCollectorAutoStartValueKind.ModuleList, ["Security Packages"]);
        }
    }
}
