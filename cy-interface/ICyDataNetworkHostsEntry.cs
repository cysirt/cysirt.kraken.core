namespace cysirt.kraken.core
{
    /// <summary>
    /// A host name of the hosts file.
    /// </summary>
    public interface ICyDataNetworkHostsEntry
    {
        int Line { get; }

        string? Address { get; }

        string? HostName { get; }
    }
}
