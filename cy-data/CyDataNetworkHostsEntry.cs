namespace cysirt.kraken.core
{
    internal class CyDataNetworkHostsEntry : ICyDataNetworkHostsEntry
    {
        public int Line { get; set; }
        public string? Address { get; set; }
        public string? HostName { get; set; }
    }
}
