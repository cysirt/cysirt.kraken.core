namespace cysirt.kraken.core
{
    internal class CyDataDnsCache : ICyDataDnsCache
    {
        public string? Entry { get; set; }
        public string? Name { get; set; }
        public string? Data { get; set; }
        public string? Section { get; set; }
        public string? Status { get; set; }
        public uint TimeToLive { get; set; }
        public string? Type { get; set; }
    }
}
