namespace cysirt.kraken.core
{
    internal class CyDataApplicationCompatibilityCache : ICyDataApplicationCompatibilityCache
    {
        public string? LastModified { get; set; }
        public string? Path { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
