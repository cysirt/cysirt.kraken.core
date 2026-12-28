namespace cysirt.kraken.core
{
    /// <summary>
    /// Coverage of an event log channel or archived event log file: tells whether the absence of events is meaningful.
    /// </summary>
    public interface ICyDataEventLogChannel
    {
        /// <summary>E.g. "Security".</summary>
        string? Name { get; }

        /// <summary>Archived event log file, null for the live channel.</summary>
        string? Source { get; }

        bool Exists { get; }

        /// <summary>Null if unknown.</summary>
        bool? Enabled { get; }

        /// <summary>"Circular", "AutoBackup" (archive when full) or "Retain" (stop when full).</summary>
        string? LogMode { get; }

        long? MaximumSizeInBytes { get; }

        long? FileSizeInBytes { get; }

        long? RecordCount { get; }

        string? OldestEventTime { get; }

        string? NewestEventTime { get; }

        string? FilePath { get; }

        /// <summary>Hashes only if the log file is readable while in use.</summary>
        ICyDataFileSystemObject? FileObject { get; }

        /// <summary>"Collected", "NotPresent", "AccessDenied" or "Error".</summary>
        string? Status { get; }

        string? StatusReason { get; }

        /// <summary>Number of collected events.</summary>
        int Collected { get; }
    }
}
