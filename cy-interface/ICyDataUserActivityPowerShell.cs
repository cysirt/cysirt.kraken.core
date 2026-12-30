namespace cysirt.kraken.core
{
    /// <summary>
    /// A history file of the PowerShell console; can contain passwords.
    /// </summary>
    public interface ICyDataUserActivityPowerShell
    {
        string? Path { get; }

        /// <summary>Creation time of the file.</summary>
        string? FirstCommandTime { get; }

        /// <summary>Last write time of the file.</summary>
        string? LastCommandTime { get; }

        ICyDataUserActivityPowerShellCommand[]? Commands { get; }
    }
}
