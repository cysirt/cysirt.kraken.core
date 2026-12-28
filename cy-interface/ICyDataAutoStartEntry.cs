namespace cysirt.kraken.core
{
    /// <summary>
    /// An auto-start entry, a row of Sysinternals Autoruns.
    /// </summary>
    public interface ICyDataAutoStartEntry
    {
        /// <summary>Autoruns category, e.g. "Logon", "Scheduled Tasks".</summary>
        string? Category { get; }

        /// <summary>Registry key, folder, task scheduler or WMI namespace.</summary>
        string? Location { get; }

        /// <summary>Value name, subkey name, file name, task path or consumer name.</summary>
        string? Entry { get; }

        /// <summary>As stored.</summary>
        string? LaunchString { get; }

        /// <summary>The file that is executed or loaded.</summary>
        string? ImagePath { get; }

        ICyDataFileSystemObject? FileObjectImage { get; }

        /// <summary>File that holds the entry: shell link of a startup folder, scheduled task file; null for registry entries.</summary>
        string? SourcePath { get; }

        /// <summary>Its creation time tells when the entry was created.</summary>
        ICyDataFileSystemObject? FileObjectSource { get; }

        /// <summary>False if disabled (StartupApproved, Autoruns, task or add-in setting, unbound WMI consumer).</summary>
        bool Enabled { get; }

        /// <summary>Null for machine wide entries.</summary>
        string? User { get; }

        /// <summary>Last write time of the registry key or file that holds the entry.</summary>
        string? Timestamp { get; }
    }
}
