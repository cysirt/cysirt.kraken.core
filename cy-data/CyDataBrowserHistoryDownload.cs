namespace cysirt.kraken.core
{
    internal class CyDataBrowserHistoryDownload : ICyDataBrowserHistoryDownload
    {
        public string? Url { get; set; }
        public string? Referrer { get; set; }
        public string? TabUrl { get; set; }
        public string? TargetPath { get; set; }
        public string? StartTime { get; set; }
        public string? EndTime { get; set; }
        public long? ReceivedBytes { get; set; }
        public long? TotalBytes { get; set; }
        public string? State { get; set; }
        public string? DangerType { get; set; }
        public string? MimeType { get; set; }
        public ICyDataZoneIdentifier? ZoneIdentifier { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
