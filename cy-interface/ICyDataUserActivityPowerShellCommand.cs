namespace cysirt.kraken.core
{
    /// <summary>
    /// A command of a PowerShell history.
    /// </summary>
    public interface ICyDataUserActivityPowerShellCommand
    {
        int Line { get; }

        string? Command { get; }
    }
}
