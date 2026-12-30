namespace cysirt.kraken.core
{
    internal class CyDataUserActivityPowerShell : ICyDataUserActivityPowerShell
    {
        public string? Path { get; set; }
        public string? FirstCommandTime { get; set; }
        public string? LastCommandTime { get; set; }
        public ICyDataUserActivityPowerShellCommand[]? Commands { get; set; }
    }
}
