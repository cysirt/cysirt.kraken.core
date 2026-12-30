namespace cysirt.kraken.core
{
    /// <summary>
    /// An entry of a history of the Explorer.
    /// </summary>
    public interface ICyDataUserActivityEntry
    {
        string? Value { get; }

        /// <summary>Only of the newest entry.</summary>
        string? Time { get; }
    }
}
