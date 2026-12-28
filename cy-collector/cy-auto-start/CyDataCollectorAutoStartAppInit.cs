namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "AppInit": DLLs loaded into every process that loads user32.dll (AppInit_DLLs)
    /// or that creates a process (AppCertDlls).
    /// </summary>
    internal sealed class CyDataCollectorAutoStartAppInit : CyDataCollectorAutoStartCategory
    {
        public override string Name => "AppInit";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\Windows NT\CurrentVersion\Windows"))
            {
                CollectValues(context, context.Machine, null, path, CyDataCollectorAutoStartValueKind.ModuleList, ["AppInit_DLLs"], wow64: wow64);
            }

            CollectValues(context, context.Machine, null, @"SYSTEM\CurrentControlSet\Control\Session Manager\AppCertDlls", CyDataCollectorAutoStartValueKind.Module);
        }
    }
}
