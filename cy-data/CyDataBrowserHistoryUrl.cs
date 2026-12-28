namespace cysirt.kraken.core
{
    internal class CyDataBrowserHistoryUrl : ICyDataBrowserHistoryUrl
    {
        public string? Url { get; set; }
        public string? Title { get; set; }
        public long? VisitCount { get; set; }
        public long? TypedCount { get; set; }
        public string? LastVisitTime { get; set; }
        public bool? Hidden { get; set; }
    }
}
