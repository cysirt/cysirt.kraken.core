namespace cysirt.kraken.core
{
    internal class CyDataUserActivity : ICyDataUserActivity
    {
        public string? User { get; set; }
        public string? Sid { get; set; }
        public string? ProfilePath { get; set; }
        public string? Status { get; set; }
        public ICyDataUserActivityProgram[]? Programs { get; set; }
        public ICyDataUserActivityEntry[]? RunCommands { get; set; }
        public ICyDataUserActivityEntry[]? TypedPaths { get; set; }
        public ICyDataUserActivityFile[]? RecentFiles { get; set; }
        public ICyDataUserActivityRemoteDesktop[]? RemoteDesktopTargets { get; set; }
        public ICyDataUserActivityPowerShell[]? PowerShellHistory { get; set; }
    }
}
