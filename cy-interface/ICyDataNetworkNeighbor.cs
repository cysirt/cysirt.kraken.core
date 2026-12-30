namespace cysirt.kraken.core
{
    /// <summary>
    /// An entry of the neighbor cache.
    /// </summary>
    public interface ICyDataNetworkNeighbor
    {
        string? Address { get; }

        string? PhysicalAddress { get; }

        /// <summary>E.g. "Reachable", "Stale", "Permanent".</summary>
        string? State { get; }

        int? InterfaceIndex { get; }

        string? InterfaceName { get; }
    }
}
