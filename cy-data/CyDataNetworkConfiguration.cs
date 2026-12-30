namespace cysirt.kraken.core
{
    internal class CyDataNetworkConfiguration : ICyDataNetworkConfiguration
    {
        public string? HostName { get; set; }
        public string? DomainName { get; set; }
        public ICyDataNetworkAdapter[]? Adapters { get; set; }
        public ICyDataNetworkRoute[]? Routes { get; set; }
        public ICyDataNetworkNeighbor[]? Neighbors { get; set; }
        public ICyDataNetworkHostsFile? HostsFile { get; set; }
        public ICyDataNetworkProxy[]? Proxies { get; set; }
        public ICyDataNetworkShare[]? Shares { get; set; }
    }
}
