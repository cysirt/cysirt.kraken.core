namespace cysirt.kraken.core
{
    /// <summary>
    /// Settings of Microsoft Defender Antivirus and the Windows Firewall.
    /// </summary>
    public interface ICyDataSecurityConfiguration
    {
        /// <summary>Null if not installed or not accessible.</summary>
        ICyDataDefender? Defender { get; }

        ICyDataDefenderExclusion[]? DefenderExclusions { get; }

        ICyDataFirewallProfile[]? FirewallProfiles { get; }

        ICyDataFirewallRule[]? FirewallRules { get; }
    }
}
