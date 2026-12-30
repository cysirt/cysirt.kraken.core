namespace cysirt.kraken.core
{
    /// <summary>
    /// An entry of the routing table.
    /// </summary>
    public interface ICyDataNetworkRoute
    {
        /// <summary>E.g. "0.0.0.0/0".</summary>
        string? Destination { get; }

        string? NextHop { get; }

        int? InterfaceIndex { get; }

        string? InterfaceName { get; }

        int? Metric { get; }

        /// <summary>Origin, e.g. "Local", "NetMgmt" (static), "Dhcp".</summary>
        string? Protocol { get; }
    }
}
