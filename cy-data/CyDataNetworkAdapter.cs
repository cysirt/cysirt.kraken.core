namespace cysirt.kraken.core
{
    internal class CyDataNetworkAdapter : ICyDataNetworkAdapter
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Id { get; set; }
        public int? InterfaceIndex { get; set; }
        public string? Type { get; set; }
        public string? Status { get; set; }
        public string? PhysicalAddress { get; set; }
        public string[]? Addresses { get; set; }
        public string[]? Gateways { get; set; }
        public string[]? DnsServers { get; set; }
        public string? DnsSuffix { get; set; }
        public bool? DhcpEnabled { get; set; }
        public string[]? DhcpServers { get; set; }
    }
}
