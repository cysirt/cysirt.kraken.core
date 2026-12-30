namespace cysirt.kraken.core
{
    /// <summary>
    /// Proxy settings of the machine or a user.
    /// </summary>
    public interface ICyDataNetworkProxy
    {
        /// <summary>"WinHttp" (machine), "WinInet" (user) or "Policy".</summary>
        string? Source { get; }

        /// <summary>Null for the machine.</summary>
        string? User { get; }

        bool Enabled { get; }

        string? Server { get; }

        string? Bypass { get; }

        string? AutoConfigurationUrl { get; }
    }
}
