namespace cysirt.kraken.core
{
    /// <summary>
    /// Metadata of the collection run.
    /// </summary>
    public interface ICyDataMeta
    {
        /// <summary>Id of the collection run.</summary>
        Guid Guid { get; }

        /// <summary>Start time of the collection.</summary>
        string? DateTime { get; }

        /// <summary>Time zone of the system, e.g. "W. Europe Standard Time".</summary>
        string? TimeZone { get; }

        /// <summary>Offset of the local time to UTC at the time of the collection, e.g. "+02:00".</summary>
        string? UtcOffset { get; }

        /// <summary>User that ran the collection.</summary>
        string? User { get; }

        /// <summary>Ran elevated.</summary>
        bool Administrator { get; }

        string? Domain { get; }

        string? Machine { get; }

        /// <summary>E.g. "Windows 11 Enterprise".</summary>
        string? OperatingSystem { get; }

        /// <summary>Feature update, e.g. "24H2".</summary>
        string? OperatingSystemVersion { get; }

        /// <summary>With the update revision, e.g. "10.0.26100.6584".</summary>
        string? OperatingSystemBuild { get; }

        string? ToolVersion { get; }

        /// <summary>Privileges enabled for the collection: which data could be read.</summary>
        string[]? Privileges { get; }

        /// <summary>
        /// "Enabled" or "Disabled", null if not configured: how far collected last access times can be trusted.
        /// </summary>
        string? LastAccessTimeUpdates { get; }

        /// <summary>
        /// Raw NtfsDisableLastAccessUpdate, e.g. "0x80000002" (bit 31: managed by the system, bit 0: updates disabled).
        /// </summary>
        string? LastAccessTimeUpdateSetting { get; }
    }
}
