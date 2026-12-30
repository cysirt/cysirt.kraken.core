namespace cysirt.kraken.core
{
    /// <summary>
    /// State of Microsoft Defender Antivirus.
    /// </summary>
    public interface ICyDataDefender
    {
        /// <summary>E.g. "Normal", "Passive Mode".</summary>
        string? RunningMode { get; }

        bool? ServiceEnabled { get; }

        bool? AntivirusEnabled { get; }

        bool? RealTimeProtectionEnabled { get; }

        bool? OnAccessProtectionEnabled { get; }

        bool? BehaviorMonitorEnabled { get; }

        bool? DownloadProtectionEnabled { get; }

        bool? NetworkInspectionEnabled { get; }

        bool? TamperProtected { get; }

        string? ProductVersion { get; }

        string? EngineVersion { get; }

        string? SignatureVersion { get; }

        string? SignatureLastUpdated { get; }

        string? LastQuickScanTime { get; }

        string? LastFullScanTime { get; }
    }
}
