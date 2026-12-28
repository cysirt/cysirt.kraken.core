namespace cysirt.kraken.core
{
    /// <summary>
    /// A file entry of the AmCache hive (old format, Root\File).
    /// </summary>
    public interface ICyDataAmCacheFileOld
    {
        int MftEntryNumber { get; }

        int MftSequenceNumber { get; }

        string? ProductName { get; }

        string? CompanyName { get; }

        string? FileVersionString { get; }

        string? FileVersionNumber { get; }

        string? FileDescription { get; }

        /// <summary>Full path as recorded.</summary>
        string? Path { get; }

        /// <summary>File system data, if the file still exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }

        string? FileExtension { get; }

        string? PeHeaderHash { get; }

        /// <summary>Id of the associated program entry.</summary>
        string? ProgramId { get; }

        string? Sha1 { get; }

        string? FileId { get; }

        string? VolumeId { get; }

        string? SwitchBackContext { get; }

        string? ProgramName { get; }

        long BinProductVersion { get; }

        ulong BinFileVersion { get; }

        int LinkerVersion { get; }

        int BinaryType { get; }

        int Local { get; }

        int GuessProgramId { get; }

        int? LanguageId { get; }

        /// <summary>Bytes.</summary>
        int? FileSize { get; }

        /// <summary>From the PE header.</summary>
        int? ImageSize { get; }

        /// <summary>From the PE header.</summary>
        uint? PeHeaderChecksum { get; }

        string? VolumeIdLastWriteTime { get; }

        string? FileIdLastWriteTime { get; }

        /// <summary>From the PE header.</summary>
        string? LinkDate { get; }

        string? LastModified { get; }

        /// <summary>Last modification time stored in the entry.</summary>
        string? LastModifiedStore { get; }

        string? Created { get; }
    }

}
