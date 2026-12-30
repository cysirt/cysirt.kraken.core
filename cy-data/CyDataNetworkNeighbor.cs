namespace cysirt.kraken.core
{
    internal class CyDataNetworkNeighbor : ICyDataNetworkNeighbor
    {
        public string? Address { get; set; }
        public string? PhysicalAddress { get; set; }
        public string? State { get; set; }
        public int? InterfaceIndex { get; set; }
        public string? InterfaceName { get; set; }
    }
}
