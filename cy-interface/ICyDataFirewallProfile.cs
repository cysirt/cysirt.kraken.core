namespace cysirt.kraken.core
{
    /// <summary>
    /// Settings of a firewall profile.
    /// </summary>
    public interface ICyDataFirewallProfile
    {
        /// <summary>"Domain", "Private" or "Public".</summary>
        string? Name { get; }

        /// <summary>"Local" or "Policy".</summary>
        string? Source { get; }

        bool? Enabled { get; }

        /// <summary>Without matching rule: "Block" or "Allow".</summary>
        string? InboundAction { get; }

        string? OutboundAction { get; }

        string? LogFile { get; }
    }
}
