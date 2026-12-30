namespace cysirt.kraken.core
{
    internal class CyDataTerminalSession : ICyDataTerminalSession
    {
        public string? Name { get; set; }
        public string? State { get; set; }
        public string? Protocol { get; set; }
        public string? ClientName { get; set; }
        public string? ClientAddress { get; set; }
        public string? ConnectTime { get; set; }
        public string? DisconnectTime { get; set; }
        public string? LastInputTime { get; set; }
    }
}
