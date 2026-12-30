namespace cysirt.kraken.core
{
    /// <summary>
    /// The hosts file that Windows uses.
    /// </summary>
    public interface ICyDataNetworkHostsFile
    {
        /// <summary>From the registry, malware can redirect it.</summary>
        string? Path { get; }

        string? LastModified { get; }

        ICyDataNetworkHostsEntry[]? Entries { get; }
    }
}
