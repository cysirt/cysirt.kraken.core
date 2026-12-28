namespace cysirt.kraken.core
{
    /// <summary>
    /// Audit policy of a subcategory (names in the language of the system, the GUID is language independent).
    /// </summary>
    public interface ICyDataAuditPolicySetting
    {
        /// <summary>E.g. "Logon/Logoff".</summary>
        string? Category { get; }

        /// <summary>E.g. "Logon".</summary>
        string? Subcategory { get; }

        string? SubcategoryGuid { get; }

        /// <summary>Success events are audited.</summary>
        bool Success { get; }

        /// <summary>Failure events are audited.</summary>
        bool Failure { get; }
    }
}
