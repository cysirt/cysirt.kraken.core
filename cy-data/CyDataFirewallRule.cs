namespace cysirt.kraken.core
{
    internal class CyDataFirewallRule : ICyDataFirewallRule
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Group { get; set; }
        public string? Source { get; set; }
        public bool Enabled { get; set; }
        public string? Direction { get; set; }
        public string? Action { get; set; }
        public string? Profiles { get; set; }
        public string? Protocol { get; set; }
        public string? LocalPorts { get; set; }
        public string? RemotePorts { get; set; }
        public string? LocalAddresses { get; set; }
        public string? RemoteAddresses { get; set; }
        public string? Program { get; set; }
        public string? Service { get; set; }
        public string? Package { get; set; }
        public string? User { get; set; }
    }
}
