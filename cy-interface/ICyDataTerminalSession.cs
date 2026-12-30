namespace cysirt.kraken.core
{
    /// <summary>
    /// A session at the console or through Remote Desktop.
    /// </summary>
    public interface ICyDataTerminalSession
    {
        /// <summary>E.g. "Console", "RDP-Tcp#3"; null if disconnected.</summary>
        string? Name { get; }

        /// <summary>E.g. "Active", "Disconnected".</summary>
        string? State { get; }

        /// <summary>"Console", "Citrix" or "RDP".</summary>
        string? Protocol { get; }

        string? ClientName { get; }

        /// <summary>As reported by the client.</summary>
        string? ClientAddress { get; }

        string? ConnectTime { get; }

        string? DisconnectTime { get; }

        string? LastInputTime { get; }
    }
}
