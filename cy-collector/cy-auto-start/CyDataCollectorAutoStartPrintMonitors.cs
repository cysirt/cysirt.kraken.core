namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Print Monitors": port monitor and print provider DLLs loaded by the spooler service.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartPrintMonitors : CyDataCollectorAutoStartCategory
    {
        public override string Name => "Print Monitors";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            CollectSubKeyValues(context, context.Machine, null, @"SYSTEM\CurrentControlSet\Control\Print\Monitors", "Driver", CyDataCollectorAutoStartValueKind.Module);
            CollectSubKeyValues(context, context.Machine, null, @"SYSTEM\CurrentControlSet\Control\Print\Providers", "Name", CyDataCollectorAutoStartValueKind.Module);
        }
    }
}
