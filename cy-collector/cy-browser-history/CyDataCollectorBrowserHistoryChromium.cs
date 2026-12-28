using System.Text.Json;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// History of Chromium-based browsers ("History" of every profile folder of "User Data").
    /// </summary>
    internal static class CyDataCollectorBrowserHistoryChromium
    {
        public const string DatabaseName = "History";

        // Core type in the lowest byte, qualifier bits above (redirects, address bar, back/forward)
        private const long CoreTransitionMask = 0xFF;

        /// <summary>
        /// Finds every folder with a history database and the folder itself (older Opera versions).
        /// </summary>
        public static List<(string Folder, string? Name, string Database)> FindProfiles(string userDataFolder)
        {
            var profiles = new List<(string Folder, string? Name, string Database)>();

            if (!Directory.Exists(userDataFolder))
            {
                return profiles;
            }

            var names = ReadProfileNames(userDataFolder);

            foreach (var folder in new[] { userDataFolder }.Concat(Directory.EnumerateDirectories(userDataFolder)))
            {
                var database = Path.Combine(folder, DatabaseName);

                if (File.Exists(database))
                {
                    profiles.Add((folder, names.GetValueOrDefault(Path.GetFileName(folder)), database));
                }
            }

            return profiles;
        }

        /// <param name="since">Null for the whole history.</param>
        public static void Read(CySqliteDatabase database, DateTimeOffset? since, CyDataBrowserHistory history)
        {
            var sinceValue = since is { } time ? ToChromiumTime(time) : 0;

            history.Urls = ReadUrls(database, sinceValue);
            history.Visits = ReadVisits(database, sinceValue);
            history.Downloads = ReadDownloads(database, sinceValue);
        }

        /// <summary>
        /// Converts microseconds since 1601, null for 0 (not set) and invalid values.
        /// </summary>
        public static DateTimeOffset? ToTime(long? value)
        {
            // DateTime.MaxValue as FILETIME in microseconds
            const long maximum = 2650467743999999999 / 10;

            return value is > 0 and < maximum ? new DateTimeOffset(DateTime.FromFileTimeUtc(value.Value * 10)) : null;
        }

        private static long ToChromiumTime(DateTimeOffset time) => time.UtcDateTime.ToFileTimeUtc() / 10;

        private static CyDataBrowserHistoryUrl[]? ReadUrls(CySqliteDatabase database, long since)
        {
            var urls = database.GetColumns("urls");

            if (urls.Count == 0)
            {
                return null;
            }

            using var statement = database.Prepare(
                $"SELECT url, title, {Column(urls, "visit_count")}, {Column(urls, "typed_count")}, {Column(urls, "last_visit_time")}, {Column(urls, "hidden")} " +
                $"FROM urls WHERE {Column(urls, "last_visit_time")} >= ?1 ORDER BY id");

            statement.Bind(1, since);

            var result = new List<CyDataBrowserHistoryUrl>();

            while (statement.Step())
            {
                CyCancellation.ThrowIfRequested();

                result.Add(new CyDataBrowserHistoryUrl
                {
                    Url = statement.GetString(0),
                    Title = statement.GetString(1),
                    VisitCount = statement.GetInt64(2),
                    TypedCount = statement.GetInt64(3),
                    LastVisitTime = ToTime(statement.GetInt64(4))?.ToStringIso(),
                    Hidden = statement.GetInt64(5) is { } hidden ? hidden != 0 : null
                });
            }

            return result.Count > 0 ? [.. result] : null;
        }

        private static CyDataBrowserHistoryVisit[]? ReadVisits(CySqliteDatabase database, long since)
        {
            var visits = database.GetColumns("visits");

            if (visits.Count == 0)
            {
                return null;
            }

            var fromUrl = visits.Contains("from_visit")
                ? "(SELECT fu.url FROM visits fv JOIN urls fu ON fu.id = fv.url WHERE fv.id = v.from_visit AND v.from_visit <> 0)"
                : "NULL";

            using var statement = database.Prepare(
                $"SELECT u.url, u.title, v.visit_time, {Column(visits, "transition", "v")}, {fromUrl}, {Column(visits, "visit_duration", "v")} " +
                "FROM visits v LEFT JOIN urls u ON u.id = v.url WHERE v.visit_time >= ?1 ORDER BY v.visit_time, v.id");

            statement.Bind(1, since);

            var result = new List<CyDataBrowserHistoryVisit>();

            while (statement.Step())
            {
                CyCancellation.ThrowIfRequested();

                var transition = statement.GetInt64(3);

                result.Add(new CyDataBrowserHistoryVisit
                {
                    Url = statement.GetString(0),
                    Title = statement.GetString(1),
                    VisitTime = ToTime(statement.GetInt64(2))?.ToStringIso(),
                    Transition = transition is { } value ? GetTransition(value) : null,
                    TransitionValue = transition,
                    FromUrl = statement.GetString(4),
                    DurationSeconds = statement.GetInt64(5) is > 0 and var duration ? duration / 1_000_000.0 : null
                });
            }

            return result.Count > 0 ? [.. result] : null;
        }

        private static CyDataBrowserHistoryDownload[]? ReadDownloads(CySqliteDatabase database, long since)
        {
            var downloads = database.GetColumns("downloads");

            if (downloads.Count == 0)
            {
                return null;
            }

            // The first URL of the redirect chain
            var url = database.GetColumns("downloads_url_chains").Count > 0
                ? "(SELECT c.url FROM downloads_url_chains c WHERE c.id = d.id ORDER BY c.chain_index LIMIT 1)"
                : "NULL";

            using var statement = database.Prepare(
                $"SELECT {url}, {Column(downloads, "referrer", "d")}, {Column(downloads, "tab_url", "d")}, {Column(downloads, "target_path", "d")}, " +
                $"{Column(downloads, "current_path", "d")}, d.start_time, {Column(downloads, "end_time", "d")}, {Column(downloads, "received_bytes", "d")}, " +
                $"{Column(downloads, "total_bytes", "d")}, {Column(downloads, "state", "d")}, {Column(downloads, "danger_type", "d")}, {Column(downloads, "mime_type", "d")} " +
                "FROM downloads d WHERE d.start_time >= ?1 ORDER BY d.start_time, d.id");

            statement.Bind(1, since);

            var result = new List<CyDataBrowserHistoryDownload>();

            while (statement.Step())
            {
                CyCancellation.ThrowIfRequested();

                result.Add(new CyDataBrowserHistoryDownload
                {
                    Url = statement.GetString(0),
                    Referrer = NullIfEmpty(statement.GetString(1)),
                    TabUrl = NullIfEmpty(statement.GetString(2)),

                    // The final path, the temporary path while the download runs
                    TargetPath = NullIfEmpty(statement.GetString(3)) ?? NullIfEmpty(statement.GetString(4)),
                    StartTime = ToTime(statement.GetInt64(5))?.ToStringIso(),
                    EndTime = ToTime(statement.GetInt64(6))?.ToStringIso(),
                    ReceivedBytes = statement.GetInt64(7),
                    TotalBytes = statement.GetInt64(8),
                    State = statement.GetInt64(9) is { } state ? GetState(state) : null,
                    DangerType = statement.GetInt64(10) is { } danger ? GetDangerType(danger) : null,
                    MimeType = NullIfEmpty(statement.GetString(11))
                });
            }

            return result.Count > 0 ? [.. result] : null;
        }

        // "Local State": profile.info_cache, folder name to "name"
        private static Dictionary<string, string> ReadProfileNames(string userDataFolder)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var localState = Path.Combine(userDataFolder, "Local State");

            if (!File.Exists(localState))
            {
                return names;
            }

            try
            {
                using var file = CyFileForensic.OpenRead(localState);
                using var document = JsonDocument.Parse(file);

                if (document.RootElement.TryGetProperty("profile", out var profile) && profile.TryGetProperty("info_cache", out var infoCache) &&
                    infoCache.ValueKind == JsonValueKind.Object)
                {
                    foreach (var entry in infoCache.EnumerateObject())
                    {
                        if (entry.Value.ValueKind == JsonValueKind.Object && entry.Value.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text)
                        {
                            names[entry.Name] = text;
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading profile names from \"{localState}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return names;
        }

        // NULL if this browser version has no such column
        private static string Column(HashSet<string> columns, string name, string? alias = null) =>
            columns.Contains(name) ? (alias != null ? $"{alias}.{name}" : name) : "NULL";

        private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

        // Core transition types (ui::PageTransition)
        private static string GetTransition(long value) => (value & CoreTransitionMask) switch
        {
            0 => "Link",
            1 => "Typed",
            2 => "Bookmark",
            3 or 4 => "Subframe",
            5 => "Generated",
            6 => "StartPage",
            7 => "FormSubmit",
            8 => "Reload",
            9 or 10 => "Keyword",
            var other => other.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };

        // history::DownloadState: 3 is an interrupted state of older versions
        private static string GetState(long value) => value switch
        {
            0 => "InProgress",
            1 => "Complete",
            2 => "Cancelled",
            3 or 4 => "Interrupted",
            var other => other.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };

        // history::DownloadDangerType
        private static string GetDangerType(long value) => value switch
        {
            0 => "NotDangerous",
            1 => "DangerousFile",
            2 => "DangerousUrl",
            3 => "DangerousContent",
            4 => "MaybeDangerousContent",
            5 => "UncommonContent",
            6 => "UserValidated",
            7 => "DangerousHost",
            8 => "PotentiallyUnwanted",
            var other => other.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
    }
}
