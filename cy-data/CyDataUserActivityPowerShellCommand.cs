namespace cysirt.kraken.core
{
    internal class CyDataUserActivityPowerShellCommand : ICyDataUserActivityPowerShellCommand
    {
        public int Line { get; set; }
        public string? Command { get; set; }
    }
}
