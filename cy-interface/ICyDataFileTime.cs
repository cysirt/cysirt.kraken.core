namespace cysirt.kraken.core
{
    /// <summary>
    /// File system time stamps of a file, as found before the collection read it.
    /// </summary>
    public interface ICyDataFileTime
    {
        string? CreationTime { get; }

        /// <summary>
        /// Only meaningful if NTFS updates last access times (see <see cref="ICyDataMeta.LastAccessTimeUpdates"/>).
        /// </summary>
        string? LastAccessTime { get; }

        string? LastWriteTime { get; }
    }
}
