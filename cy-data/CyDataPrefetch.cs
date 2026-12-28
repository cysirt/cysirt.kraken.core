namespace cysirt.kraken.core
{
    internal class CyDataPrefetch : ICyDataPrefetch
    {
        public string? FileName { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
        public ICyDataPrefetchEntry[]? Entries { get; set; }
    }
}
