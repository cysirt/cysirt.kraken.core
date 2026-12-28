namespace cysirt.kraken.core
{
    internal class CyDataAmCacheFileOld : ICyDataAmCacheFileOld
    {
        public int MftEntryNumber { get; set; }
        public int MftSequenceNumber { get; set; }
        public string? ProductName { get; set; }
        public string? CompanyName { get; set; }
        public string? FileVersionString { get; set; }
        public string? FileVersionNumber { get; set; }
        public string? FileDescription { get; set; }
        public string? Path { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
        public string? FileExtension { get; set; }
        public string? PeHeaderHash { get; set; }
        public string? ProgramId { get; set; }
        public string? Sha1 { get; set; }
        public string? FileId { get; set; }
        public string? VolumeId { get; set; }
        public string? SwitchBackContext { get; set; }
        public string? ProgramName { get; set; }
        public long BinProductVersion { get; set; }
        public ulong BinFileVersion { get; set; }
        public int LinkerVersion { get; set; }
        public int BinaryType { get; set; }
        public int Local { get; set; }
        public int GuessProgramId { get; set; }
        public int? LanguageId { get; set; }
        public int? FileSize { get; set; }
        public int? ImageSize { get; set; }
        public uint? PeHeaderChecksum { get; set; }
        public string? VolumeIdLastWriteTime { get; set; }
        public string? FileIdLastWriteTime { get; set; }
        public string? LinkDate { get; set; }
        public string? LastModified { get; set; }
        public string? LastModifiedStore { get; set; }
        public string? Created { get; set; }
    }
}
