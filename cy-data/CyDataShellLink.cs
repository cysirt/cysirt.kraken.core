namespace cysirt.kraken.core
{
    internal class CyDataShellLink : ICyDataShellLink
    {
        public ICyDataFile? File { get; set; }
        public string? TargetPath { get; set; }
        public ICyDataFileSystemObject? FileObjectTarget { get; set; }
    }
}
