namespace cysirt.kraken.core
{
    internal class CyDataTcpConnection : ICyDataTcpConnection
    {
        public string? CreationTime { get; set; }
        public string? LocalAddress { get; set; }
        public string? LocalHostName { get; set; }
        public ushort LocalPort { get; set; }
        public string? RemoteAddress { get; set; }
        public string? RemoteHostName { get; set; }
        public ushort RemotePort { get; set; }
        public ICyDataProcessReference? Process { get; set; }
        public string? State { get; set; }
    }
}
