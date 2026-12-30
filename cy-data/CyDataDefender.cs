namespace cysirt.kraken.core
{
    internal class CyDataDefender : ICyDataDefender
    {
        public string? RunningMode { get; set; }
        public bool? ServiceEnabled { get; set; }
        public bool? AntivirusEnabled { get; set; }
        public bool? RealTimeProtectionEnabled { get; set; }
        public bool? OnAccessProtectionEnabled { get; set; }
        public bool? BehaviorMonitorEnabled { get; set; }
        public bool? DownloadProtectionEnabled { get; set; }
        public bool? NetworkInspectionEnabled { get; set; }
        public bool? TamperProtected { get; set; }
        public string? ProductVersion { get; set; }
        public string? EngineVersion { get; set; }
        public string? SignatureVersion { get; set; }
        public string? SignatureLastUpdated { get; set; }
        public string? LastQuickScanTime { get; set; }
        public string? LastFullScanTime { get; set; }
    }
}
