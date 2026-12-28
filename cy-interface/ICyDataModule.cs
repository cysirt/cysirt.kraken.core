namespace cysirt.kraken.core
{
    /// <summary>
    /// A module (portable executable file).
    /// </summary>
    public interface ICyDataModule : ICyDataFileSystemObject
    {
        ICyDataFile? File { get; }

        ICyDataFileVersionInformation? FileVersionInformation { get; }

        ICyDataPortableExecutable? PortableExecutable { get; }

        ICyDataAuthenticode? Authenticode { get; }
    }
}
