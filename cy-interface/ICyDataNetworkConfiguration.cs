namespace cysirt.kraken.core
{
    /// <summary>
    /// Network configuration of the machine.
    /// </summary>
    public interface ICyDataNetworkConfiguration
    {
        string? HostName { get; }

        /// <summary>Primary DNS suffix.</summary>
        string? DomainName { get; }

        ICyDataNetworkAdapter[]? Adapters { get; }

        ICyDataNetworkRoute[]? Routes { get; }

        /// <summary>Neighbor cache (ARP, NDP).</summary>
        ICyDataNetworkNeighbor[]? Neighbors { get; }

        ICyDataNetworkHostsFile? HostsFile { get; }

        ICyDataNetworkProxy[]? Proxies { get; }

        ICyDataNetworkShare[]? Shares { get; }
    }
}
