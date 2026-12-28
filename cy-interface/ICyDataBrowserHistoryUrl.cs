namespace cysirt.kraken.core
{
    /// <summary>
    /// A visited URL of a browser history.
    /// </summary>
    public interface ICyDataBrowserHistoryUrl
    {
        string? Url { get; }

        string? Title { get; }

        long? VisitCount { get; }

        /// <summary>Chromium: times the URL was typed, Firefox: 0 or 1.</summary>
        long? TypedCount { get; }

        string? LastVisitTime { get; }

        /// <summary>Hidden in the history view, e.g. subframes, redirect sources.</summary>
        bool? Hidden { get; }
    }
}
