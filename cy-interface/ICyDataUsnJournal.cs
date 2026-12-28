namespace cysirt.kraken.core
{
    /// <summary>
    /// The USN journal of a volume.
    /// </summary>
    public interface ICyDataUsnJournal
    {
        /// <summary>
        /// All files and directories of the volume with their last USN, also those without changes in the journal.
        /// </summary>
        ICyDataUsnJournalEntry[]? Entries { get; }

        /// <summary>
        /// Change records of the period of collection (see <see cref="ICyCoreConfiguration.UsnJournalDays"/>).
        /// </summary>
        ICyDataUsnJournalEntry[]? Changes { get; }

        /// <summary>E.g. "NTFS".</summary>
        string? Format { get; }

        /// <summary>Changes when the journal is deleted and recreated.</summary>
        ulong JournalId { get; }

        /// <summary>
        /// Taken from the journal id; a journal created long after the volume was probably deleted and recreated.
        /// </summary>
        string? JournalCreationTime { get; }

        /// <summary>First USN that can still be read, older records were overwritten.</summary>
        long FirstUsn { get; }

        /// <summary>USN of the next record.</summary>
        long NextUsn { get; }

        /// <summary>Greater than 0 if the journal was deleted and recreated (e.g. "fsutil usn deletejournal").</summary>
        long LowestValidUsn { get; }

        /// <summary>Bytes, older records are overwritten beyond it.</summary>
        ulong MaximumSize { get; }

        /// <summary>Oldest change of the whole journal, also with a shorter period of collection.</summary>
        string? OldestChangeTime { get; }

        /// <summary>Newest change of the whole journal.</summary>
        string? NewestChangeTime { get; }

        string? Label { get; }

        /// <summary>E.g. "C:\".</summary>
        string? Name { get; }

        string? RootDirectory { get; }

        /// <summary>E.g. "Fixed".</summary>
        string? Type { get; }
    }
}
