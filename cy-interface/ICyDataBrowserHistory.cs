namespace cysirt.kraken.core
{
    /// <summary>
    /// History of one browser profile of a user, read from a copy of the history database.
    /// </summary>
    public interface ICyDataBrowserHistory
    {
        /// <summary>E.g. "Google Chrome".</summary>
        string? Browser { get; }

        /// <summary>"Chromium" or "Firefox".</summary>
        string? Engine { get; }

        /// <summary>DOMAIN\User.</summary>
        string? User { get; }

        /// <summary>Folder name, e.g. "Default", "abcd1234.default-release".</summary>
        string? Profile { get; }

        /// <summary>Display name, null if not configured.</summary>
        string? ProfileName { get; }

        string? ProfilePath { get; }

        string? DatabaseFile { get; }

        /// <summary>"Collected", "AccessDenied" or "Error".</summary>
        string? Status { get; }

        string? StatusReason { get; }

        /// <summary>Oldest collected visit.</summary>
        string? OldestVisitTime { get; }

        /// <summary>Newest collected visit.</summary>
        string? NewestVisitTime { get; }

        ICyDataBrowserHistoryUrl[]? Urls { get; }

        /// <summary>In the order of time.</summary>
        ICyDataBrowserHistoryVisit[]? Visits { get; }

        ICyDataBrowserHistoryDownload[]? Downloads { get; }
    }
}
