namespace cysirt.kraken.core
{
    /// <summary>
    /// A prefetch file.
    /// </summary>
    public interface ICyDataPrefetch
    {
        string? FileName { get; }

        /// <summary>The prefetch file; its creation and last write time are about the first and last run.</summary>
        ICyDataFileSystemObject? FileObject { get; }

        ICyDataPrefetchEntry[]? Entries { get; }
    }
}
