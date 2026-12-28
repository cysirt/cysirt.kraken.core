namespace cysirt.kraken.core
{
    /// <summary>
    /// Mark of the Web of a file (alternate data stream "Zone.Identifier").
    /// </summary>
    public interface ICyDataZoneIdentifier
    {
        /// <summary>0 local machine, 1 intranet, 2 trusted sites, 3 internet, 4 restricted sites.</summary>
        int? ZoneId { get; }

        /// <summary>E.g. "Internet".</summary>
        string? Zone { get; }

        /// <summary>Page the download was started from.</summary>
        string? ReferrerUrl { get; }

        /// <summary>URL the file was downloaded from.</summary>
        string? HostUrl { get; }
    }
}
