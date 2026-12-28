namespace cysirt.kraken.core
{
    internal class CyDataUdpConnection : ICyDataUdpConnection
    {
        public string? CreationTime { get; set; }
        public string? LocalAddress { get; set; }
        public string? LocalHostName { get; set; }
        public ushort LocalPort { get; set; }
        public ICyDataProcessReference? Process { get; set; }
    }
}
