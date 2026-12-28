namespace cysirt.kraken.core
{
    /// <summary>
    /// A file linked to a program entry of the AmCache hive (old format).
    /// </summary>
    public interface ICyDataAmCacheProgramFile
    {
        /// <summary>GUID of the linked program entry.</summary>
        string? SourceGuid { get; }

        string? File { get; }

        /// <summary>If the file still exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }
    }
}
