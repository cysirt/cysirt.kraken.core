namespace cysirt.kraken.core
{
    /// <summary>
    /// Result of the event log collection.
    /// </summary>
    public interface ICyDataEventLogCollection
    {
        ICyDataEventLogConfiguration? Configuration { get; }

        /// <summary>Coverage of the collected channels and archived event log files.</summary>
        ICyDataEventLogChannel[]? Channels { get; }

        ICyDataEventLog[]? Events { get; }
    }
}
