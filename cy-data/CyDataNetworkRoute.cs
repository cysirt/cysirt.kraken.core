namespace cysirt.kraken.core
{
    internal class CyDataNetworkRoute : ICyDataNetworkRoute
    {
        public string? Destination { get; set; }
        public string? NextHop { get; set; }
        public int? InterfaceIndex { get; set; }
        public string? InterfaceName { get; set; }
        public int? Metric { get; set; }
        public string? Protocol { get; set; }
    }
}
