namespace cysirt.kraken.core
{
    internal class CyDataUsnJournal : ICyDataUsnJournal
    {
        public ICyDataUsnJournalEntry[]? Changes { get; set; }
        public ICyDataUsnJournalEntry[]? Entries { get; set; }
        public string? Format { get; set; }
        public ulong JournalId { get; set; }
        public string? JournalCreationTime { get; set; }
        public long FirstUsn { get; set; }
        public long NextUsn { get; set; }
        public long LowestValidUsn { get; set; }
        public ulong MaximumSize { get; set; }
        public string? OldestChangeTime { get; set; }
        public string? NewestChangeTime { get; set; }
        public string? Label { get; set; }
        public string? Name { get; set; }
        public string? RootDirectory { get; set; }
        public string? Type { get; set; }
    }
}
