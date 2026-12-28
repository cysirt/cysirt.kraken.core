namespace cysirt.kraken.core
{
    /// <summary>
    /// An entry of the Application Compatibility Cache (ShimCache).
    /// </summary>
    public interface ICyDataApplicationCompatibilityCache
    {
        /// <summary>Last modification time of the file as recorded.</summary>
        string? LastModified { get; }

        /// <summary>As recorded.</summary>
        string? Path { get; }

        /// <summary>If the file still exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }
    }
}
