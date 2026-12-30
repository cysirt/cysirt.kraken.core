namespace cysirt.kraken.core
{
    internal class CyDataNetworkHostsFile : ICyDataNetworkHostsFile
    {
        public string? Path { get; set; }
        public string? LastModified { get; set; }
        public ICyDataNetworkHostsEntry[]? Entries { get; set; }
    }
}
