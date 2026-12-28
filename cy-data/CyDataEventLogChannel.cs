namespace cysirt.kraken.core
{
    internal class CyDataEventLogChannel : ICyDataEventLogChannel
    {
        public string? Name { get; set; }
        public string? Source { get; set; }
        public bool Exists { get; set; }
        public bool? Enabled { get; set; }
        public string? LogMode { get; set; }
        public long? MaximumSizeInBytes { get; set; }
        public long? FileSizeInBytes { get; set; }
        public long? RecordCount { get; set; }
        public string? OldestEventTime { get; set; }
        public string? NewestEventTime { get; set; }
        public string? FilePath { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
        public string? Status { get; set; }
        public string? StatusReason { get; set; }
        public int Collected { get; set; }
    }
}
