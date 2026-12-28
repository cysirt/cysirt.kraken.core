namespace cysirt.kraken.core
{
    internal class CyDataEventLog : ICyDataEventLog
    {
        public string? Channel { get; set; }
        public string? Provider { get; set; }
        public int EventId { get; set; }
        public long? RecordId { get; set; }
        public string? TimeCreated { get; set; }
        public string? Computer { get; set; }
        public string? UserSid { get; set; }
        public int? Level { get; set; }
        public int? Task { get; set; }
        public int? Opcode { get; set; }
        public string? Keywords { get; set; }
        public string? AuditResult { get; set; }
        public int? Version { get; set; }
        public int? ProcessId { get; set; }
        public int? ThreadId { get; set; }
        public string? ActivityId { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public Dictionary<string, string?>? Data { get; set; }
        public Dictionary<string, ICyDataFileSystemObject>? FileObjects { get; set; }
        public string? Message { get; set; }
        public string? Source { get; set; }
    }
}
