namespace cysirt.kraken.core
{
    /// <summary>
    /// A download of a browser.
    /// </summary>
    public interface ICyDataBrowserHistoryDownload
    {
        /// <summary>The first URL of a redirect chain.</summary>
        string? Url { get; }

        /// <summary>Chromium only.</summary>
        string? Referrer { get; }

        /// <summary>URL of the tab that started the download (Chromium only).</summary>
        string? TabUrl { get; }

        string? TargetPath { get; }

        /// <summary>For Firefox the time the download was recorded.</summary>
        string? StartTime { get; }

        string? EndTime { get; }

        long? ReceivedBytes { get; }

        long? TotalBytes { get; }

        /// <summary>"Complete", "InProgress", "Cancelled", "Interrupted", "Paused", "Blocked", the raw value for others.</summary>
        string? State { get; }

        /// <summary>Chromium only, e.g. "NotDangerous", "DangerousFile", "UserValidated".</summary>
        string? DangerType { get; }

        /// <summary>Chromium only.</summary>
        string? MimeType { get; }

        /// <summary>Mark of the Web of the downloaded file, null if none.</summary>
        ICyDataZoneIdentifier? ZoneIdentifier { get; }

        /// <summary>Null if the file no longer exists.</summary>
        ICyDataFileSystemObject? FileObject { get; }
    }
}
