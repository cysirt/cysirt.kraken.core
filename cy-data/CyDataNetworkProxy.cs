namespace cysirt.kraken.core
{
    internal class CyDataNetworkProxy : ICyDataNetworkProxy
    {
        public string? Source { get; set; }
        public string? User { get; set; }
        public bool Enabled { get; set; }
        public string? Server { get; set; }
        public string? Bypass { get; set; }
        public string? AutoConfigurationUrl { get; set; }
    }
}
