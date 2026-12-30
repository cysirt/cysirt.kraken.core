namespace cysirt.kraken.core
{
    /// <summary>
    /// A network adapter with its addresses.
    /// </summary>
    public interface ICyDataNetworkAdapter
    {
        /// <summary>E.g. "Ethernet".</summary>
        string? Name { get; }

        string? Description { get; }

        string? Id { get; }

        int? InterfaceIndex { get; }

        /// <summary>E.g. "Ethernet", "Wireless80211".</summary>
        string? Type { get; }

        /// <summary>E.g. "Up".</summary>
        string? Status { get; }

        /// <summary>E.g. "00-15-5D-01-02-03".</summary>
        string? PhysicalAddress { get; }

        /// <summary>With prefix length, e.g. "192.168.1.10/24".</summary>
        string[]? Addresses { get; }

        string[]? Gateways { get; }

        string[]? DnsServers { get; }

        string? DnsSuffix { get; }

        bool? DhcpEnabled { get; }

        string[]? DhcpServers { get; }
    }
}
