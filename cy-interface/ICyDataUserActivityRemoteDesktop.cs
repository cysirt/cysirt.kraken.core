namespace cysirt.kraken.core
{
    /// <summary>
    /// A computer the user connected to with Remote Desktop.
    /// </summary>
    public interface ICyDataUserActivityRemoteDesktop
    {
        string? Host { get; }

        /// <summary>Last used.</summary>
        string? UserName { get; }

        /// <summary>Last change, about the last connection.</summary>
        string? Time { get; }
    }
}
