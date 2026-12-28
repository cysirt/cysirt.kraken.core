namespace cysirt.kraken.core
{
    /// <summary>
    /// Logging configuration of the system: explains why certain events are (not) available.
    /// </summary>
    public interface ICyDataEventLogConfiguration
    {
        /// <summary>Per subcategory, requires elevation.</summary>
        ICyDataAuditPolicySetting[]? AuditPolicy { get; }

        /// <summary>E.g. "ProcessCreationIncludeCmdLine", "PowerShell.ScriptBlockLogging", "Sysmon.Service".</summary>
        Dictionary<string, string?>? Settings { get; }
    }
}
