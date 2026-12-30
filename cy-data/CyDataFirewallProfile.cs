namespace cysirt.kraken.core
{
    internal class CyDataFirewallProfile : ICyDataFirewallProfile
    {
        public string? Name { get; set; }
        public string? Source { get; set; }
        public bool? Enabled { get; set; }
        public string? InboundAction { get; set; }
        public string? OutboundAction { get; set; }
        public string? LogFile { get; set; }
    }
}
