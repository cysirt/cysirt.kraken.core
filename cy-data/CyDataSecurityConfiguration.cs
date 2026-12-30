namespace cysirt.kraken.core
{
    internal class CyDataSecurityConfiguration : ICyDataSecurityConfiguration
    {
        public ICyDataDefender? Defender { get; set; }
        public ICyDataDefenderExclusion[]? DefenderExclusions { get; set; }
        public ICyDataFirewallProfile[]? FirewallProfiles { get; set; }
        public ICyDataFirewallRule[]? FirewallRules { get; set; }
    }
}
