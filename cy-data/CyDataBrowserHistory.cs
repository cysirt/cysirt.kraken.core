namespace cysirt.kraken.core
{
    internal class CyDataBrowserHistory : ICyDataBrowserHistory
    {
        public string? Browser { get; set; }
        public string? Engine { get; set; }
        public string? User { get; set; }
        public string? Profile { get; set; }
        public string? ProfileName { get; set; }
        public string? ProfilePath { get; set; }
        public string? DatabaseFile { get; set; }
        public string? Status { get; set; }
        public string? StatusReason { get; set; }
        public string? OldestVisitTime { get; set; }
        public string? NewestVisitTime { get; set; }
        public ICyDataBrowserHistoryUrl[]? Urls { get; set; }
        public ICyDataBrowserHistoryVisit[]? Visits { get; set; }
        public ICyDataBrowserHistoryDownload[]? Downloads { get; set; }
    }
}
