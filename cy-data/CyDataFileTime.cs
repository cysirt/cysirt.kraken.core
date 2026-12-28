namespace cysirt.kraken.core
{
    internal class CyDataFileTime : ICyDataFileTime
    {
        public string? CreationTime { get; set; }
        public string? LastAccessTime { get; set; }
        public string? LastWriteTime { get; set; }
    }
}
