namespace cysirt.kraken.core
{
    internal class CyDataUsnJournalEntry : ICyDataUsnJournalEntry
    {
        public string[]? ChangeReason { get; set; }
        public string[]? FileAttributes { get; set; }
        public string? FileName { get; set; }
        public ulong FileReferenceNumber { get; set; }
        public ulong FileReferenceNumberParent { get; set; }
        public bool IsDirectory { get; set; }
        public string? Name { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
        public uint SecurityId { get; set; }
        public string[]? SourceInfo { get; set; }
        public string? TimeStamp { get; set; }
        public long Usn { get; set; }
        public ushort Version { get; set; }

        // Time stamp as FILETIME for the period filter, 0 if the record has none (version 4); not part of the output
        internal long FileTime { get; set; }
    }
}
