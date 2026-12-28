namespace cysirt.kraken.core
{
    /// <summary>
    /// A single visit of a URL: the timeline of the browser history.
    /// </summary>
    public interface ICyDataBrowserHistoryVisit
    {
        string? Url { get; }

        string? Title { get; }

        string? VisitTime { get; }

        /// <summary>
        /// The same terms for both engines: "Link", "Typed", "Bookmark", "Reload", "FormSubmit", "Keyword", "Generated",
        /// "StartPage", "Subframe", "Embed", "Redirect", "Download", the raw value for others.
        /// </summary>
        string? Transition { get; }

        /// <summary>Chromium: transition with qualifier bits (0x40000000 client, 0x80000000 server redirect), Firefox: visit_type.</summary>
        long? TransitionValue { get; }

        /// <summary>Link or redirect source, null if unknown.</summary>
        string? FromUrl { get; }

        /// <summary>Time the page was shown (Chromium only), null if unknown.</summary>
        double? DurationSeconds { get; }
    }
}
