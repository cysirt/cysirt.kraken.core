namespace cysirt.kraken.core
{
    internal class CyDataUserActivityProgram : ICyDataUserActivityProgram
    {
        public string? Source { get; set; }
        public string? Path { get; set; }
        public int? RunCount { get; set; }
        public int? FocusCount { get; set; }
        public double? FocusSeconds { get; set; }
        public string? LastRunTime { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
