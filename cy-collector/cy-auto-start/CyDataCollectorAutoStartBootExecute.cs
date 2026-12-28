namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Boot Execute": native programs started by the session manager before Windows starts (e.g. "autocheck autochk *").
    /// </summary>
    internal sealed class CyDataCollectorAutoStartBootExecute : CyDataCollectorAutoStartCategory
    {
        public override string Name => "Boot Execute";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            CollectValues(context, context.Machine, null, @"SYSTEM\CurrentControlSet\Control\Session Manager", CyDataCollectorAutoStartValueKind.Command, ["BootExecute", "BootExecuteNoPnpSync", "SetupExecute", "Execute", "S0InitialCommand", "PlatformExecute"]);
            CollectValues(context, context.Machine, null, @"SYSTEM\CurrentControlSet\Control\ServiceControlManagerExtension", CyDataCollectorAutoStartValueKind.Module, [string.Empty]);
        }
    }
}
