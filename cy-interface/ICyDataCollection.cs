namespace cysirt.kraken.core
{
    /// <summary>
    /// How a data set was collected, one entry per data set, also for those not selected.
    /// </summary>
    public interface ICyDataCollection
    {
        /// <summary>E.g. "event-log".</summary>
        string? DataSet { get; }

        /// <summary>
        /// "Collected", "Empty" (nothing there), "Failed" (no data because of the problems in <see cref="Messages"/>) or
        /// "NotSelected".
        /// </summary>
        string? Status { get; }

        /// <summary>As on the command line, e.g. "days=7"; null for the default settings.</summary>
        string[]? Arguments { get; }

        string? StartTime { get; }

        double? DurationSeconds { get; }

        /// <summary>Null if the data set is not a list.</summary>
        int? EntryCount { get; }

        /// <summary>Warnings and errors, limited in number: what is missing and why.</summary>
        string[]? Messages { get; }

        /// <summary>All warnings and errors, also those not in <see cref="Messages"/>.</summary>
        int MessageCount { get; }
    }
}
