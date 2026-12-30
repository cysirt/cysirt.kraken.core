namespace cysirt.kraken.core
{
    /// <summary>
    /// Account a process runs under.
    /// </summary>
    public interface ICyDataProcessAccount
    {
        /// <summary>The security identifier if the account has no name (e.g. a deleted account).</summary>
        string? User { get; }

        string? Domain { get; }

        string? Sid { get; }
    }
}
