namespace cysirt.kraken.core
{
    internal class CyDataDriver : ICyDataDriver
    {
        public string? FileNameNative { get; set; }
        public string? FileName { get; set; }
        public ICyDataFileSystemObject? FileObject { get; set; }
    }
}
