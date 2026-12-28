namespace cysirt.kraken.core
{
    /// <summary>
    /// A forensically relevant event log record.
    /// </summary>
    public interface ICyDataEventLog
    {
        /// <summary>E.g. "Security".</summary>
        string? Channel { get; }

        /// <summary>E.g. "Microsoft-Windows-Security-Auditing".</summary>
        string? Provider { get; }

        int EventId { get; }

        long? RecordId { get; }

        string? TimeCreated { get; }

        string? Computer { get; }

        string? UserSid { get; }

        /// <summary>E.g. 2 (error), 3 (warning), 4 (information).</summary>
        int? Level { get; }

        int? Task { get; }

        int? Opcode { get; }

        /// <summary>E.g. "0x8020000000000000".</summary>
        string? Keywords { get; }

        /// <summary>"Success" or "Failure" of audit events, language independent.</summary>
        string? AuditResult { get; }

        int? Version { get; }

        int? ProcessId { get; }

        int? ThreadId { get; }

        string? ActivityId { get; }

        /// <summary>From the event catalog, e.g. "Logon", "Persistence".</summary>
        string? Category { get; }

        /// <summary>From the event catalog.</summary>
        string? Description { get; }

        /// <summary>
        /// Named values by name, unnamed values as "Data_0", nested user data fields as "Parent.Child".
        /// </summary>
        Dictionary<string, string?>? Data { get; }

        /// <summary>The existing files of the path values of <see cref="Data"/>, by data name.</summary>
        Dictionary<string, ICyDataFileSystemObject>? FileObjects { get; }

        /// <summary>Only if requested, in the language of the collecting system.</summary>
        string? Message { get; }

        /// <summary>Archived event log file, null for the live event log.</summary>
        string? Source { get; }
    }
}
