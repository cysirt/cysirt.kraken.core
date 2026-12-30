namespace cysirt.kraken.core
{
    internal class CyDataCollection : ICyDataCollection
    {
        public string? DataSet { get; set; }
        public string? Status { get; set; }
        public string[]? Arguments { get; set; }
        public string? StartTime { get; set; }
        public double? DurationSeconds { get; set; }
        public int? EntryCount { get; set; }
        public string[]? Messages { get; set; }
        public int MessageCount { get; set; }
    }
}
