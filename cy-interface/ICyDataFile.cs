namespace cysirt.kraken.core
{
    /// <summary>
    /// A file that is not a portable executable.
    /// </summary>
    public interface ICyDataFile : ICyDataFileSystemObject
    {
        string? Name { get; }

        /// <summary>Full path.</summary>
        string? FileName { get; }

        string? Attributes { get; }

        long Size { get; }

        ICyDataFileTime? Times { get; }

        /// <summary>Hashes and entropy of the content.</summary>
        ICyDataHash? Hashes { get; }
    }
}
