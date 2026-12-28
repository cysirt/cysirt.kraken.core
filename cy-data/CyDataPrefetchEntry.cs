namespace cysirt.kraken.core
{
    internal class CyDataPrefetchEntry : ICyDataPrefetchEntry
    {
        public string? FileName { get; set; }
        public ICyDataFileSystemObject? FileObjectExecutable { get; set; }
        public string? Executable { get; set; }
        public int ExecutableSize { get; set; }
        public string[]? LastRunTimes { get; set; }
        public int RunCount { get; set; }
        public string[]? ReferencedFiles { get; set; }
        public Dictionary<string, ICyDataFileSystemObject>? FileObjectsReferenced { get; set; }
    }
}
