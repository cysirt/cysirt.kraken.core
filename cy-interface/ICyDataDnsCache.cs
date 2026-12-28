namespace cysirt.kraken.core
{
    /// <summary>
    /// An entry of the DNS client cache.
    /// </summary>
    public interface ICyDataDnsCache
    {
        /// <summary>Name the record was resolved for.</summary>
        string? Entry { get; }

        /// <summary>Differs from the entry for records of a CNAME chain.</summary>
        string? Name { get; }

        /// <summary>E.g. the IP address of an A record or the target name of a CNAME record.</summary>
        string? Data { get; }

        /// <summary>Answer, authority or additional.</summary>
        string? Section { get; }

        string? Status { get; }

        /// <summary>Remaining seconds.</summary>
        uint TimeToLive { get; }

        /// <summary>E.g. "A", "AAAA", "CNAME".</summary>
        string? Type { get; }
    }
}
