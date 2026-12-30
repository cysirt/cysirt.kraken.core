namespace cysirt.kraken.core
{
    /// <summary>
    /// A rule of the Windows Firewall.
    /// </summary>
    public interface ICyDataFirewallRule
    {
        string? Id { get; }

        /// <summary>In the language of the system.</summary>
        string? Name { get; }

        string? Description { get; }

        string? Group { get; }

        /// <summary>"Local", "Policy", "App" or "Service".</summary>
        string? Source { get; }

        bool Enabled { get; }

        /// <summary>"In" or "Out".</summary>
        string? Direction { get; }

        /// <summary>"Allow" or "Block".</summary>
        string? Action { get; }

        /// <summary>E.g. "Domain, Private"; null for all.</summary>
        string? Profiles { get; }

        /// <summary>E.g. "TCP"; null for all.</summary>
        string? Protocol { get; }

        string? LocalPorts { get; }

        string? RemotePorts { get; }

        string? LocalAddresses { get; }

        string? RemoteAddresses { get; }

        string? Program { get; }

        string? Service { get; }

        /// <summary>Name or SID of the app package.</summary>
        string? Package { get; }

        /// <summary>Owner of an app rule.</summary>
        string? User { get; }
    }
}
