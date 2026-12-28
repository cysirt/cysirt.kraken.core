namespace cysirt.kraken.core
{
    /// <summary>
    /// A TCP connection or listening socket.
    /// </summary>
    public interface ICyDataTcpConnection
    {
        string? CreationTime { get; }

        string? LocalAddress { get; }

        /// <summary>Only with host name resolution.</summary>
        string? LocalHostName { get; }

        ushort LocalPort { get; }

        string? RemoteAddress { get; }

        /// <summary>Only with host name resolution.</summary>
        string? RemoteHostName { get; }

        ushort RemotePort { get; }

        ICyDataProcessReference? Process { get; }

        /// <summary>E.g. "Listen", "Established".</summary>
        string? State { get; }
    }
}
