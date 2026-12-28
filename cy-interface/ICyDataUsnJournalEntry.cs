namespace cysirt.kraken.core
{
    /// <summary>
    /// A change of a file or directory in the USN journal.
    /// </summary>
    public interface ICyDataUsnJournalEntry
    {
        /// <summary>E.g. file created, data overwritten, renamed, deleted.</summary>
        string[]? ChangeReason { get; }

        /// <summary>At the time of the change.</summary>
        string[]? FileAttributes { get; }

        /// <summary>Full path, if it could be resolved.</summary>
        string? FileName { get; }

        /// <summary>MFT entry and sequence number.</summary>
        ulong FileReferenceNumber { get; }

        ulong FileReferenceNumberParent { get; }

        bool IsDirectory { get; }

        /// <summary>File name as recorded.</summary>
        string? Name { get; }

        /// <summary>Only in the change records, if the file still exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }

        uint SecurityId { get; }

        /// <summary>E.g. replication or data management.</summary>
        string[]? SourceInfo { get; }

        string? TimeStamp { get; }

        long Usn { get; }

        /// <summary>Major version of the USN record format.</summary>
        ushort Version { get; }
    }
}
