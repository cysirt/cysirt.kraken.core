using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal sealed record CyCacheUsnJournalDirectoryEntry
    {
        public string? FileName { get; init; }
        public ulong FileReferenceNumber { get; init; }
        public ulong FileReferenceNumberParent { get; init; }
    }

    // By file reference number
    internal sealed class CyCacheUsnJournalDirectory : CyCache<CyCacheUsnJournalDirectory, ulong, CyCacheUsnJournalDirectoryEntry>
    { }
}
