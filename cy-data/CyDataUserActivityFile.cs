namespace cysirt.kraken.core
{
    internal class CyDataUserActivityFile : ICyDataUserActivityFile
    {
        public string? Source { get; set; }
        public string? Name { get; set; }
        public string? TargetPath { get; set; }
        public string? FirstOpenTime { get; set; }
        public string? LastOpenTime { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
