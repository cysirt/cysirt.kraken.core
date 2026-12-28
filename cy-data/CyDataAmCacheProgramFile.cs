namespace cysirt.kraken.core
{
    internal class CyDataAmCacheProgramFile : ICyDataAmCacheProgramFile
    {
        public string? SourceGuid { get; set; }
        public string? File { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
