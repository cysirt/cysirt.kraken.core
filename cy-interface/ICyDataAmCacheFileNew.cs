namespace cysirt.kraken.core
{
    /// <summary>
    /// A file entry of the AmCache hive (new format, InventoryApplicationFile).
    /// </summary>
    public interface ICyDataAmCacheFileNew
    {
        /// <summary>E.g. "pe64_amd64".</summary>
        string? BinaryType { get; }

        string? BinFileVersion { get; }

        string? BinProductVersion { get; }

        /// <summary>SHA-1 of the first 31.4 MB.</summary>
        string? Sha1 { get; }

        /// <summary>Part of the operating system.</summary>
        bool OsComponent { get; }

        bool PeFile { get; }

        int Language { get; }

        /// <summary>From the PE header.</summary>
        string? LinkDate { get; }

        /// <summary>Hash of the long path, the key of the entry.</summary>
        string? LongPathHash { get; }

        /// <summary>Full path as recorded.</summary>
        string? Path { get; }

        /// <summary>File system data, if the file still exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }

        string? Name { get; }

        string? ApplicationName { get; }

        string? ProductName { get; }

        string? ProductVersion { get; }

        /// <summary>Id of the associated program entry.</summary>
        string? ProgramId { get; }

        string? Publisher { get; }

        /// <summary>Bytes.</summary>
        long Size { get; }

        /// <summary>USN of the file at the time of recording.</summary>
        ulong Usn { get; }

        string? Version { get; }

        string? FileExtension { get; }

        string? Description { get; }

        /// <summary>Last write time of the registry key of the entry.</summary>
        string? FileKeyLastWriteTimes { get; }
    }
}
