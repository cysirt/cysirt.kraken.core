namespace cysirt.kraken.core
{
    internal class CyDataAutoStartEntry : ICyDataAutoStartEntry
    {
        public string? Category { get; set; }
        public string? Location { get; set; }
        public string? Entry { get; set; }
        public string? LaunchString { get; set; }
        public string? ImagePath { get; set; }
        public ICyDataFileSystemObject? FileObjectImage { get; set; }
        public string? SourcePath { get; set; }
        public ICyDataFileSystemObject? FileObjectSource { get; set; }
        public bool Enabled { get; set; }
        public string? User { get; set; }
        public string? Timestamp { get; set; }
    }
}
