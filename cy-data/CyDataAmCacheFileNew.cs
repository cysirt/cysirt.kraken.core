namespace cysirt.kraken.core
{
    internal class CyDataAmCacheFileNew : ICyDataAmCacheFileNew
    {
        public string? BinaryType { get; set; }
        public string? BinFileVersion { get; set; }
        public string? BinProductVersion { get; set; }
        public string? Sha1 { get; set; }
        public bool OsComponent { get; set; }
        public bool PeFile { get; set; }
        public int Language { get; set; }
        public string? LinkDate { get; set; }
        public string? LongPathHash { get; set; }
        public string? Path { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
        public string? Name { get; set; }
        public string? ApplicationName { get; set; }
        public string? ProductName { get; set; }
        public string? ProductVersion { get; set; }
        public string? ProgramId { get; set; }
        public string? Publisher { get; set; }
        public long Size { get; set; }
        public ulong Usn { get; set; }
        public string? Version { get; set; }
        public string? FileExtension { get; set; }
        public string? Description { get; set; }
        public string? FileKeyLastWriteTimes { get; set; }
    }
}
