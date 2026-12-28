using System.Globalization;
using System.Text.Json;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// History of Firefox ("places.sqlite"), downloads are annotations in "moz_annos".
    /// </summary>
    internal static class CyDataCollectorBrowserHistoryFirefox
    {
        public const string DatabaseName = "places.sqlite";

        /// <summary>
        /// Finds the profiles of "profiles.ini" and every folder of "Profiles" with a database, also profiles removed
        /// from "profiles.ini".
        /// </summary>
        public static List<(string Folder, string? Name, string Database)> FindProfiles(string firefoxFolder)
        {
            var profiles = new List<(string Folder, string? Name, string Database)>();

            if (!Directory.Exists(firefoxFolder))
            {
                return profiles;
            }

            var folders = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            foreach (var (folder, name) in ReadProfilesIni(firefoxFolder))
            {
                folders.TryAdd(folder, name);
            }

            var profilesFolder = Path.Combine(firefoxFolder, "Profiles");

            if (Directory.Exists(profilesFolder))
            {
                foreach (var folder in Directory.EnumerateDirectories(profilesFolder))
                {
                    folders.TryAdd(Path.GetFullPath(folder), null);
                }
            }

            foreach (var (folder, name) in folders)
            {
                var database = Path.Combine(folder, DatabaseName);

                if (File.Exists(database))
                {
                    profiles.Add((folder, name, database));
                }
            }

            return profiles;
        }

        /// <param name="since">Null for the whole history.</param>
        public static void Read(CySqliteDatabase database, DateTimeOffset? since, CyDataBrowserHistory history)
        {
            var sinceValue = since is { } time ? ToFirefoxTime(time) : 0;

            history.Urls = ReadUrls(database, sinceValue);
            history.Visits = ReadVisits(database, sinceValue);
            history.Downloads = ReadDownloads(database, sinceValue);
        }

        /// <summary>
        /// Converts a PRTime (microseconds since 1970), null for 0 (not set) and invalid values.
        /// </summary>
        public static DateTimeOffset? ToTime(long? value)
        {
            // DateTime.MaxValue in microseconds since 1970
            const long maximum = (3155378975999999999 - 621355968000000000) / 10;

            return value is > 0 and < maximum ? DateTimeOffset.UnixEpoch.AddTicks(value.Value * 10) : null;
        }

        private static long ToFirefoxTime(DateTimeOffset time) => (time.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks) / 10;

        private static CyDataBrowserHistoryUrl[]? ReadUrls(CySqliteDatabase database, long since)
        {
            var places = database.GetColumns("moz_places");

            if (places.Count == 0)
            {
                return null;
            }

            // Places without visit (e.g. bookmarks never opened) have no last visit
            using var statement = database.Prepare(
                $"SELECT url, title, {Column(places, "visit_count")}, {Column(places, "typed")}, last_visit_date, {Column(places, "hidden")} " +
                "FROM moz_places WHERE last_visit_date >= ?1 ORDER BY id");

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
            var visits = database.GetColumns("moz_historyvisits");

            if (visits.Count == 0)
            {
                return null;
            }

            var fromUrl = visits.Contains("from_visit")
                ? "(SELECT fp.url FROM moz_historyvisits fv JOIN moz_places fp ON fp.id = fv.place_id WHERE fv.id = v.from_visit AND v.from_visit <> 0)"
                : "NULL";

            using var statement = database.Prepare(
                $"SELECT p.url, p.title, v.visit_date, {Column(visits, "visit_type", "v")}, {fromUrl} " +
                "FROM moz_historyvisits v LEFT JOIN moz_places p ON p.id = v.place_id WHERE v.visit_date >= ?1 ORDER BY v.visit_date, v.id");

            statement.Bind(1, since);

            var result = new List<CyDataBrowserHistoryVisit>();

            while (statement.Step())
            {
                CyCancellation.ThrowIfRequested();

                var visitType = statement.GetInt64(3);

                result.Add(new CyDataBrowserHistoryVisit
                {
                    Url = statement.GetString(0),
                    Title = statement.GetString(1),
                    VisitTime = ToTime(statement.GetInt64(2))?.ToStringIso(),
                    Transition = visitType is { } value ? GetTransition(value) : null,
                    TransitionValue = visitType,
                    FromUrl = statement.GetString(4)
                });
            }

            return result.Count > 0 ? [.. result] : null;
        }

        private static CyDataBrowserHistoryDownload[]? ReadDownloads(CySqliteDatabase database, long since)
        {
            if (database.GetColumns("moz_annos").Count == 0 || database.GetColumns("moz_anno_attributes").Count == 0)
            {
                return null;
            }

            using var statement = database.Prepare(
                "SELECT p.url, destination.content, metadata.content, destination.dateAdded " +
                "FROM moz_annos destination " +
                "JOIN moz_anno_attributes da ON da.id = destination.anno_attribute_id AND da.name = 'downloads/destinationFileURI' " +
                "JOIN moz_places p ON p.id = destination.place_id " +
                "LEFT JOIN moz_anno_attributes ma ON ma.name = 'downloads/metaData' " +
                "LEFT JOIN moz_annos metadata ON metadata.place_id = destination.place_id AND metadata.anno_attribute_id = ma.id " +
                "WHERE destination.dateAdded >= ?1 ORDER BY destination.dateAdded, destination.id");

            statement.Bind(1, since);

            var result = new List<CyDataBrowserHistoryDownload>();

            while (statement.Step())
            {
                CyCancellation.ThrowIfRequested();

                var download = new CyDataBrowserHistoryDownload
                {
                    Url = statement.GetString(0),
                    TargetPath = ToPath(statement.GetString(1)),
                    StartTime = ToTime(statement.GetInt64(3))?.ToStringIso()
                };

                ReadMetadata(statement.GetString(2), download);

                result.Add(download);
            }

            return result.Count > 0 ? [.. result] : null;
        }

        // JSON: "state", "endTime" (milliseconds since 1970), "fileSize"
        private static void ReadMetadata(string? metadata, CyDataBrowserHistoryDownload download)
        {
            if (string.IsNullOrEmpty(metadata))
            {
                return;
            }

            try
            {
                using var document = JsonDocument.Parse(metadata);
                var root = document.RootElement;

                if (root.TryGetProperty("state", out var state) && state.TryGetInt64(out var stateValue))
                {
                    download.State = GetState(stateValue);
                }

                if (root.TryGetProperty("endTime", out var endTime) && endTime.TryGetInt64(out var endTimeValue) && endTimeValue > 0)
                {
                    download.EndTime = DateTimeOffset.FromUnixTimeMilliseconds(endTimeValue).ToStringIso();
                }

                if (root.TryGetProperty("fileSize", out var fileSize) && fileSize.TryGetInt64(out var fileSizeValue))
                {
                    download.TotalBytes = fileSizeValue;
                }
            }
            catch (Exception e) when (e is JsonException or ArgumentOutOfRangeException)
            {
                CyLog.Debug($"Reading download metadata failed (reason: \"{e.ToMessage()}\")");
            }
        }

        // Sections "Profile..." with "Path" (relative to the Firefox folder unless "IsRelative=0") and "Name"
        private static List<(string Folder, string? Name)> ReadProfilesIni(string firefoxFolder)
        {
            var profiles = new List<(string Folder, string? Name)>();
            var profilesIni = Path.Combine(firefoxFolder, "profiles.ini");

            if (!File.Exists(profilesIni))
            {
                return profiles;
            }

            try
            {
                using var file = CyFileForensic.OpenRead(profilesIni);
                using var reader = new StreamReader(file);

                string? section = null;
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                void AddProfile()
                {
                    if (section != null && section.StartsWith("Profile", StringComparison.OrdinalIgnoreCase) && values.TryGetValue("Path", out var path) && path.Length > 0)
                    {
                        var relative = !values.TryGetValue("IsRelative", out var isRelative) || isRelative != "0";
                        var folder = relative ? Path.Combine(firefoxFolder, path.Replace('/', '\\')) : path;

                        profiles.Add((Path.GetFullPath(folder), values.GetValueOrDefault("Name")));
                    }
                }

                for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
                {
                    line = line.Trim();

                    if (line.StartsWith('[') && line.EndsWith(']'))
                    {
                        AddProfile();

                        section = line[1..^1];
                        values.Clear();
                    }
                    else if (line.IndexOf('=') is > 0 and var separator)
                    {
                        values[line[..separator].Trim()] = line[(separator + 1)..].Trim();
                    }
                }

                AddProfile();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading Firefox profiles from \"{profilesIni}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return profiles;
        }

        // E.g. "file:///C:/Users/bob/Downloads/setup.exe"
        private static string? ToPath(string? uri) =>
            Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.IsFile ? parsed.LocalPath : uri;

        // NULL if this Firefox version has no such column
        private static string Column(HashSet<string> columns, string name, string? alias = null) =>
            columns.Contains(name) ? (alias != null ? $"{alias}.{name}" : name) : "NULL";

        // nsINavHistoryService transition types
        private static string GetTransition(long value) => value switch
        {
            1 => "Link",
            2 => "Typed",
            3 => "Bookmark",
            4 => "Embed",
            5 or 6 => "Redirect",
            7 => "Download",
            8 => "Subframe",
            9 => "Reload",
            var other => other.ToString(CultureInfo.InvariantCulture)
        };

        // Download metadata states of DownloadHistory
        private static string GetState(long value) => value switch
        {
            1 => "Complete",
            2 => "Interrupted",
            3 => "Cancelled",
            4 => "Paused",
            6 or 8 => "Blocked",
            var other => other.ToString(CultureInfo.InvariantCulture)
        };
    }
}
