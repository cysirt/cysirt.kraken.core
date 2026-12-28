namespace cysirt.kraken.core
{
    internal class CyDataFile : ICyDataFile
    {
        public string? Name { get; set; }
        public string? FileName { get; set; }
        public string? Attributes { get; set; }
        public long Size { get; set; }
        public ICyDataFileTime? Times { get; set; }
        public ICyDataHash? Hashes { get; set; }
    }
}
