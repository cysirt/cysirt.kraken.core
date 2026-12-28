namespace cysirt.kraken.core
{
    internal class CyDataBrowserHistoryVisit : ICyDataBrowserHistoryVisit
    {
        public string? Url { get; set; }
        public string? Title { get; set; }
        public string? VisitTime { get; set; }
        public string? Transition { get; set; }
        public long? TransitionValue { get; set; }
        public string? FromUrl { get; set; }
        public double? DurationSeconds { get; set; }
    }
}
