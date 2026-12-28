namespace cysirt.kraken.core
{
    internal class CyDataModule : ICyDataModule
    {
        public ICyDataFile? File { get; set; }
        public ICyDataFileVersionInformation? FileVersionInformation { get; set; }
        public ICyDataPortableExecutable? PortableExecutable { get; set; }
        public ICyDataAuthenticode? Authenticode { get; set; }
    }
}
