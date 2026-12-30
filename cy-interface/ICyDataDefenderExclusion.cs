namespace cysirt.kraken.core
{
    /// <summary>
    /// Something that Microsoft Defender Antivirus does not scan.
    /// </summary>
    public interface ICyDataDefenderExclusion
    {
        /// <summary>"Path", "Extension", "Process" or "IpAddress".</summary>
        string? Type { get; }

        string? Value { get; }

        /// <summary>"Local" or "Policy".</summary>
        string? Source { get; }

        /// <summary>Of the list, not of the single exclusion.</summary>
        string? LastModified { get; }
    }
}
