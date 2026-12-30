namespace cysirt.kraken.core
{
    /// <summary>
    /// A logon session with its terminal session; without administrative privileges, only the own logon sessions have details.
    /// </summary>
    public interface ICyDataLogonSession
    {
        /// <summary>As in the event log and of processes, e.g. "0x3e7"; null if only the terminal session is accessible.</summary>
        string? LogonId { get; }

        string? User { get; }

        string? Domain { get; }

        string? Sid { get; }

        /// <summary>E.g. "Interactive", "RemoteInteractive", "Network", "Service".</summary>
        string? LogonType { get; }

        /// <summary>E.g. "Kerberos", "NTLM".</summary>
        string? AuthenticationPackage { get; }

        string? LogonTime { get; }

        string? LogonServer { get; }

        string? DnsDomain { get; }

        string? UserPrincipalName { get; }

        int? SessionId { get; }

        /// <summary>Null for logons without desktop, e.g. network and services.</summary>
        ICyDataTerminalSession? TerminalSession { get; }
    }
}
