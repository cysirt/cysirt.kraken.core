namespace cysirt.kraken.core
{
    /// <summary>
    /// A program the user started.
    /// </summary>
    public interface ICyDataUserActivityProgram
    {
        /// <summary>"UserAssist" (Explorer) or "BackgroundActivityModerator" (all programs, about a week).</summary>
        string? Source { get; }

        /// <summary>Path or app id; the shortcut if started through one.</summary>
        string? Path { get; }

        int? RunCount { get; }

        int? FocusCount { get; }

        double? FocusSeconds { get; }

        string? LastRunTime { get; }

        ICyDataFileSystemObject? FileObject { get; }
    }
}
