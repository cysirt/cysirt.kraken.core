namespace cysirt.kraken.core
{
    /// <summary>
    /// What a user did on the machine, from the user's registry hive and profile.
    /// </summary>
    public interface ICyDataUserActivity
    {
        /// <summary>DOMAIN\User.</summary>
        string? User { get; }

        string? Sid { get; }

        string? ProfilePath { get; }

        /// <summary>"Collected" or "AccessDenied" (at least a part is missing).</summary>
        string? Status { get; }

        ICyDataUserActivityProgram[]? Programs { get; }

        /// <summary>Run dialog, newest first.</summary>
        ICyDataUserActivityEntry[]? RunCommands { get; }

        /// <summary>Address bar of the Explorer, newest first.</summary>
        ICyDataUserActivityEntry[]? TypedPaths { get; }

        ICyDataUserActivityFile[]? RecentFiles { get; }

        ICyDataUserActivityRemoteDesktop[]? RemoteDesktopTargets { get; }

        ICyDataUserActivityPowerShell[]? PowerShellHistory { get; }
    }
}
