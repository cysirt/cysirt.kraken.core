namespace cysirt.kraken.core
{
    /// <summary>
    /// A UDP endpoint.
    /// </summary>
    public interface ICyDataUdpConnection
    {
        string? CreationTime { get; }

        string? LocalAddress { get; }

        /// <summary>Only with host name resolution.</summary>
        string? LocalHostName { get; }

        ushort LocalPort { get; }

        ICyDataProcessReference? Process { get; }
    }
}
