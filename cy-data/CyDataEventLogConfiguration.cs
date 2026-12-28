namespace cysirt.kraken.core
{
    internal class CyDataEventLogConfiguration : ICyDataEventLogConfiguration
    {
        public ICyDataAuditPolicySetting[]? AuditPolicy { get; set; }
        public Dictionary<string, string?>? Settings { get; set; }
    }
}
