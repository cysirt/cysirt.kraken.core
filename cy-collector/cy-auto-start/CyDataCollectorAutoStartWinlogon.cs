namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Winlogon": credential providers, group policy extensions, notification packages,
    /// boot verification and setup programs, screen savers.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartWinlogon : CyDataCollectorAutoStartCategory
    {
        private const string Authentication = @"Software\Microsoft\Windows\CurrentVersion\Authentication";
        private const string Winlogon = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";

        public override string Name => "Winlogon";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            CollectSubKeyClsids(context, machine, null, $@"{Authentication}\Credential Providers");
            CollectSubKeyClsids(context, machine, null, $@"{Authentication}\Credential Provider Filters");
            CollectSubKeyClsids(context, machine, null, $@"{Authentication}\PLAP Providers");

            CollectSubKeyValues(context, machine, null, $@"{Winlogon}\GPExtensions", "DllName", CyDataCollectorAutoStartValueKind.Module);
            CollectSubKeyValues(context, machine, null, $@"{Winlogon}\Notify", "DllName", CyDataCollectorAutoStartValueKind.Module);

            CollectValues(context, machine, null, @"SYSTEM\CurrentControlSet\Control\BootVerificationProgram", CyDataCollectorAutoStartValueKind.Command, ["ImagePath"]);
            CollectValues(context, machine, null, @"SYSTEM\Setup", CyDataCollectorAutoStartValueKind.Command, ["CmdLine"]);

            foreach (var user in context.Users)
            {
                CollectValues(context, user.Hive, user, @"Control Panel\Desktop", CyDataCollectorAutoStartValueKind.Command, ["SCRNSAVE.EXE"]);
                CollectValues(context, user.Hive, user, @"Software\Policies\Microsoft\Windows\Control Panel\Desktop", CyDataCollectorAutoStartValueKind.Command, ["SCRNSAVE.EXE"]);
            }
        }
    }
}
