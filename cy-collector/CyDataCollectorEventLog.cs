using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the events of the event log catalog from the live and archived event logs, with the coverage of every
    /// channel and the logging configuration.
    /// </summary>
    internal partial class CyDataCollectorEventLog : ICyDataCollector
    {
        private const string DataName = "event-log";

        public string Name => DataName;

        // Windows rejects queries with more than 23 conditions, leaves room for the provider and time conditions
        private const int MaximumEventIdsPerQuery = 20;

        private const long KeywordAuditSuccess = 0x0020000000000000;
        private const long KeywordAuditFailure = 0x0010000000000000;

        // Event data can contain control characters that XML 1.0 does not allow, such events must not be lost (an attacker
        // could hide events this way)
        private static readonly XmlReaderSettings EventXmlSettings = new() { CheckCharacters = false };

        // C0 control characters except tab, line feed and carriage return
        private static readonly SearchValues<char> InvalidXmlCharacters = SearchValues.Create(
            "\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u000B\u000C\u000E\u000F" +
            "\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F");

        // Security, System, Sysmon, AppLocker, Defender, PowerShell, task scheduler, firewall and BITS events
        private static readonly HashSet<string> PathDataNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "NewProcessName", "ParentProcessName", "ProcessName", "CallerProcessName", "Process Name", "ImagePath", "ServiceFileName",
            "Application", "ApplicationPath", "ModifyingApplication", "processPath",
            "Image", "ParentImage", "SourceImage", "TargetImage", "ImageLoaded", "TargetFilename",
            "FilePath", "FullFilePath", "Path", "ActionName"
        };

        private const string DefenderFilePrefix = "file:_";

        private static readonly string SystemDrive = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? "C:";

        private sealed record Options(int? Days, bool IncludeMessage, bool FileObjects, ICyCoreConfiguration Configuration);

        private static class Status
        {
            public const string Collected = "Collected";
            public const string NotPresent = "NotPresent";
            public const string AccessDenied = "AccessDenied";
            public const string Error = "Error";
        }

        internal CyDataCollectorEventLog() { }

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            var timer = Stopwatch.StartNew();

            var options = new Options(
                coreConfiguration.EventLogDays,
                (coreConfiguration.EventLogArguments & ICyCoreConfiguration.EventLogArgument.IncludeMessage) != 0,
                coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.EventLog),
                coreConfiguration);

            var roles = CyDataCollectorEventLogHostRoleDetector.Detect();

            CyLog.Information($"Collecting {DataName} data (server roles: \"{roles}\", period: \"{(options.Days.HasValue ? $"last {options.Days} days" : "all events")}\", message: {options.IncludeMessage}, file objects: {options.FileObjects})");

            var catalog = CyDataCollectorEventLogCatalog.GetEvents(roles).ToList();

            var collection = new CyDataEventLogCollection
            {
                Configuration = CyDataCollectorEventLogConfigurationReader.Read()
            };

            var channels = new List<ICyDataEventLogChannel>();
            var events = new List<ICyDataEventLog>();

            try
            {
                using var session = new EventLogSession();

                var logNames = new HashSet<string>(session.GetLogNames(), StringComparer.OrdinalIgnoreCase);

                foreach (var channelRules in catalog.GroupBy(item => item.Channel, StringComparer.OrdinalIgnoreCase))
                {
                    CyCancellation.ThrowIfRequested();

                    channels.Add(CollectChannel(session, logNames, channelRules.Key, [.. channelRules], options, events));
                }

                CollectArchives(session, catalog, options, channels, events);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            collection.Channels = channels.Count > 0 ? [.. channels] : null;
            collection.Events = events.Count > 0 ? [.. events] : null;

            var container = new CyDataContainer<ICyDataEventLogCollection>
            {
                Name = DataName,
                Data = collection
            };

            var statusSummary = string.Join(", ", channels.GroupBy(channel => channel.Status).Select(group => $"{group.Key}: {group.Count()}"));

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\", events: {events.Count}, channels: {channels.Count} ({statusSummary}))");

            return container;
        }

        private static CyDataEventLogChannel CollectChannel(EventLogSession session, HashSet<string> logNames, string name, IReadOnlyList<CyDataCollectorEventLogEvent> rules, Options options, List<ICyDataEventLog> events)
        {
            var channel = new CyDataEventLogChannel
            {
                Name = name,
                Exists = logNames.Contains(name)
            };

            if (!channel.Exists)
            {
                channel.Status = Status.NotPresent;

                CyLog.Debug($"Event log channel \"{name}\" is not present");

                return channel;
            }

            ReadChannelInformation(session, channel, name, PathType.LogName);
            channel.FileObject = options.FileObjects ? CyDataCollectorFileSystemObject.Collect(channel.FilePath, options.Configuration) : null;
            CollectEvents(session, channel, name, PathType.LogName, rules, options, null, events);

            return channel;
        }

        // Written when a log is full and set to archive
        private static void CollectArchives(EventLogSession session, IReadOnlyList<CyDataCollectorEventLogEvent> catalog, Options options, List<ICyDataEventLogChannel> channels, List<ICyDataEventLog> events)
        {
            var logDirectory = Path.Combine(Environment.SystemDirectory, "winevt", "Logs");

            List<string> archiveFiles;

            try
            {
                archiveFiles = [.. Directory.EnumerateFiles(logDirectory, "Archive-*.evtx")];
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                CyLog.Information($"Archived event logs in \"{logDirectory}\" not accessible (reason: \"{e.ToMessage()}\")");

                return;
            }

            foreach (var archiveFile in archiveFiles)
            {
                CyCancellation.ThrowIfRequested();

                var match = RegExArchiveFileName().Match(Path.GetFileName(archiveFile));

                if (!match.Success)
                {
                    continue;
                }

                // "/" in channel names is encoded as "%4" in file names
                var channelName = match.Groups[1].Value.Replace("%4", "/");
                var rules = catalog.Where(item => item.Channel.Equals(channelName, StringComparison.OrdinalIgnoreCase)).ToList();

                if (rules.Count == 0)
                {
                    continue;
                }

                var channel = new CyDataEventLogChannel
                {
                    Name = channelName,
                    Source = archiveFile,
                    Exists = true,
                    FilePath = archiveFile
                };

                ReadChannelInformation(session, channel, archiveFile, PathType.FilePath);
                channel.FileObject = options.FileObjects ? CyDataCollectorFileSystemObject.Collect(archiveFile, options.Configuration) : null;
                CollectEvents(session, channel, archiveFile, PathType.FilePath, rules, options, archiveFile, events);

                channels.Add(channel);
            }
        }

        // Configuration of live channels only
        private static void ReadChannelInformation(EventLogSession session, CyDataEventLogChannel channel, string path, PathType pathType)
        {
            if (pathType == PathType.LogName)
            {
                try
                {
                    using var configuration = new EventLogConfiguration(path, session);

                    channel.Enabled = configuration.IsEnabled;
                    channel.LogMode = configuration.LogMode.ToString();
                    channel.MaximumSizeInBytes = configuration.MaximumSizeInBytes;
                    channel.FilePath = string.IsNullOrEmpty(configuration.LogFilePath) ? null : Environment.ExpandEnvironmentVariables(configuration.LogFilePath);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Debug($"Reading configuration of event log channel \"{path}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }

            try
            {
                var information = session.GetLogInformation(path, pathType);

                channel.RecordCount = information.RecordCount;
                channel.FileSizeInBytes = information.FileSize;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading information of event log \"{path}\" failed (reason: \"{e.ToMessage()}\")");
            }

            channel.OldestEventTime = ReadEventTime(session, path, pathType, newest: false);
            channel.NewestEventTime = ReadEventTime(session, path, pathType, newest: true);
        }

        private static string? ReadEventTime(EventLogSession session, string path, PathType pathType, bool newest)
        {
            try
            {
                using var reader = new EventLogReader(new EventLogQuery(path, pathType, "*") { Session = session, ReverseDirection = newest });
                using var record = reader.ReadEvent();

                return record?.TimeCreated is { } timeCreated ? new DateTimeOffset(timeCreated).ToStringIso() : null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return null;
            }
        }

        // Errors are reported in the channel status
        private static void CollectEvents(EventLogSession session, CyDataEventLogChannel channel, string path, PathType pathType, IReadOnlyList<CyDataCollectorEventLogEvent> rules, Options options, string? source, List<ICyDataEventLog> events)
        {
            var rulesById = rules.Where(rule => rule.EventId != null).ToLookup(rule => rule.EventId!.Value);
            var channelRules = rules.Where(rule => rule.EventId == null).ToList();

            // Queries can overlap (rules with and without provider)
            var recordIds = new HashSet<long>();

            channel.Status = Status.Collected;

            foreach (var query in BuildQueries(rules, options.Days))
            {
                try
                {
                    using var reader = new EventLogReader(new EventLogQuery(path, pathType, query) { Session = session, ReverseDirection = true });

                    for (var record = reader.ReadEvent(); record != null; record = reader.ReadEvent())
                    {
                        CyCancellation.ThrowIfRequested();

                        using (record)
                        {
                            if (record.RecordId is { } recordId && !recordIds.Add(recordId))
                            {
                                continue;
                            }

                            try
                            {
                                var rule = FindRule(rulesById, channelRules, record.ProviderName, record.Id);

                                events.Add(CreateEvent(record, rule, options, source));

                                channel.Collected++;
                            }
                            catch (Exception e) when (e is not OperationCanceledException)
                            {
                                CyLog.Warning($"Reading of {DataName} record \"{record.RecordId}\" of \"{path}\" failed (reason: \"{e.ToMessage()}\")");
                            }
                        }
                    }
                }
                catch (UnauthorizedAccessException e)
                {
                    channel.Status = Status.AccessDenied;
                    channel.StatusReason = e.ToMessage();

                    CyLog.Warning($"Reading of event log \"{path}\" failed, administrative permissions required (reason: \"{e.ToMessage()}\")");

                    return;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    channel.Status = Status.Error;
                    channel.StatusReason = e.ToMessage();

                    CyLog.Warning($"Reading of event log \"{path}\" failed (query: \"{query}\", reason: \"{e.ToMessage()}\")");
                }
            }

            CyLog.Debug($"Collection of event log \"{path}\" completed (events: {channel.Collected}, status: \"{channel.Status}\")");
        }

        // Per provider: all events if a rule covers the whole channel, otherwise the event ids in batches
        private static IEnumerable<string> BuildQueries(IReadOnlyList<CyDataCollectorEventLogEvent> rules, int? days)
        {
            var timeCondition = days.HasValue
                ? $"TimeCreated[timediff(@SystemTime) <= {((long)days.Value * 24 * 60 * 60 * 1000).ToString(CultureInfo.InvariantCulture)}]"
                : null;

            foreach (var providerRules in rules.GroupBy(rule => rule.Provider ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                var provider = providerRules.Key.Length > 0 ? providerRules.Key : null;

                if (providerRules.Any(rule => rule.EventId == null))
                {
                    yield return BuildQuery(provider, null, timeCondition);

                    continue;
                }

                foreach (var eventIds in providerRules.Select(rule => rule.EventId!.Value).Distinct().Order().Chunk(MaximumEventIdsPerQuery))
                {
                    yield return BuildQuery(provider, eventIds, timeCondition);
                }
            }
        }

        private static string BuildQuery(string? provider, int[]? eventIds, string? timeCondition)
        {
            var conditions = new List<string>();

            if (provider != null)
            {
                conditions.Add($"Provider[@Name='{provider}']");
            }

            if (eventIds != null)
            {
                conditions.Add($"({string.Join(" or ", eventIds.Select(eventId => $"EventID={eventId.ToString(CultureInfo.InvariantCulture)}"))})");
            }

            if (timeCondition != null)
            {
                conditions.Add(timeCondition);
            }

            return conditions.Count > 0 ? $"*[System[{string.Join(" and ", conditions)}]]" : "*";
        }

        private static CyDataCollectorEventLogEvent? FindRule(ILookup<int, CyDataCollectorEventLogEvent> rulesById, List<CyDataCollectorEventLogEvent> channelRules, string? provider, int eventId)
        {
            bool Matches(CyDataCollectorEventLogEvent rule) => rule.Provider == null || string.Equals(rule.Provider, provider, StringComparison.OrdinalIgnoreCase);

            return rulesById[eventId].FirstOrDefault(Matches) ?? channelRules.FirstOrDefault(Matches);
        }

        private static CyDataEventLog CreateEvent(EventRecord record, CyDataCollectorEventLogEvent? rule, Options options, string? source)
        {
            var keywords = record.Keywords;
            var data = ExtractData(record.ToXml());

            return new CyDataEventLog
            {
                Channel = record.LogName,
                Provider = record.ProviderName,
                EventId = record.Id,
                RecordId = record.RecordId,
                TimeCreated = record.TimeCreated is { } timeCreated ? new DateTimeOffset(timeCreated).ToStringIso() : null,
                Computer = record.MachineName,
                UserSid = Safe(() => record.UserId?.Value),
                Level = record.Level,
                Task = record.Task,
                Opcode = record.Opcode,
                Keywords = keywords is { } keywordValue ? $"0x{keywordValue:X16}" : null,
                AuditResult = keywords is { } auditKeywords
                    ? (auditKeywords & KeywordAuditSuccess) != 0 ? "Success" : (auditKeywords & KeywordAuditFailure) != 0 ? "Failure" : null
                    : null,
                Version = record.Version,
                ProcessId = record.ProcessId,
                ThreadId = record.ThreadId,
                ActivityId = record.ActivityId?.ToString("D"),
                Category = rule?.Category,
                Description = rule?.Description,
                Data = data,
                FileObjects = options.FileObjects ? CollectFileObjects(data, options.Configuration) : null,
                Message = options.IncludeMessage ? Safe(record.FormatDescription) : null,
                Source = source
            };
        }

        // The existing files of path values, by data name
        private static Dictionary<string, ICyDataFileSystemObject>? CollectFileObjects(Dictionary<string, string?>? data, ICyCoreConfiguration coreConfiguration)
        {
            Dictionary<string, ICyDataFileSystemObject>? result = null;

            foreach (var (name, value) in data ?? [])
            {
                if (PathDataNames.Contains(GetBaseName(name)) && ToFilePath(value) is { } fileName &&
                    CyDataCollectorFileSystemObject.Collect(fileName, coreConfiguration) is { } fileObject)
                {
                    (result ??= new Dictionary<string, ICyDataFileSystemObject>(StringComparer.OrdinalIgnoreCase))[name] = fileObject;
                }
            }

            return result;
        }

        // Without parent ("Parent.Child") and number of repeated names ("Name_2")
        private static string GetBaseName(string name)
        {
            var baseName = name[(name.LastIndexOf('.') + 1)..];
            var separator = baseName.LastIndexOf('_');

            return separator > 0 && baseName[(separator + 1)..].All(char.IsAsciiDigit) ? baseName[..separator] : baseName;
        }

        // Defender ("file:_C:\x.zip->(Zip); ..."), AppLocker (%OSDRIVE%), kernel and device paths; null if no local path
        private static string? ToFilePath(string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "-")
            {
                return null;
            }

            var path = value.Trim().Trim('"');

            if (path.StartsWith(DefenderFilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                path = path[DefenderFilePrefix.Length..].Split(';')[0].Split("->")[0].Trim();
            }

            path = Environment.ExpandEnvironmentVariables(path.Replace("%OSDRIVE%", SystemDrive, StringComparison.OrdinalIgnoreCase));
            path = CyFileForensic.FromNativePath(path);

            return path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathFullyQualified(path) ? path : null;
        }

        // Unnamed EventData values as "Data_0", nested UserData fields as "Parent.Child", the UserData element as "UserDataElement"
        private static Dictionary<string, string?>? ExtractData(string xml)
        {
            using var stringReader = new StringReader(EscapeInvalidCharacters(xml));
            using var xmlReader = XmlReader.Create(stringReader, EventXmlSettings);

            var root = XDocument.Load(xmlReader).Root;

            if (root == null)
            {
                return null;
            }

            var ns = root.Name.Namespace;
            var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            if (root.Element(ns + "EventData") is { } eventData)
            {
                var unnamed = 0;

                foreach (var element in eventData.Elements())
                {
                    if (element.Name.LocalName.Equals("Data", StringComparison.OrdinalIgnoreCase))
                    {
                        var name = element.Attribute("Name")?.Value;

                        AddUnique(result, string.IsNullOrEmpty(name) ? $"Data_{unnamed++}" : name, element.Value);
                    }
                    else
                    {
                        AddUnique(result, element.Name.LocalName, element.Value);
                    }
                }
            }

            if (root.Element(ns + "UserData") is { } userData)
            {
                foreach (var element in userData.Elements())
                {
                    AddUnique(result, "UserDataElement", element.Name.LocalName);

                    Flatten(result, element, null);
                }
            }

            return result.Count > 0 ? result : null;
        }

        // Character references are accepted without character checks, raw control characters are not
        private static string EscapeInvalidCharacters(string xml)
        {
            if (xml.AsSpan().IndexOfAny(InvalidXmlCharacters) < 0)
            {
                return xml;
            }

            var builder = new StringBuilder(xml.Length + 16);

            foreach (var c in xml)
            {
                if (InvalidXmlCharacters.Contains(c))
                {
                    builder.Append(CultureInfo.InvariantCulture, $"&#x{(int)c:X};");
                }
                else
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static void Flatten(Dictionary<string, string?> result, XElement element, string? path)
        {
            foreach (var attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration))
            {
                AddUnique(result, Combine(path, attribute.Name.LocalName), attribute.Value);
            }

            if (element.HasElements)
            {
                foreach (var child in element.Elements())
                {
                    Flatten(result, child, Combine(path, child.Name.LocalName));
                }
            }
            else if (path != null)
            {
                AddUnique(result, path, element.Value);
            }
        }

        private static string Combine(string? path, string name) => path == null ? name : $"{path}.{name}";

        // Repeated names get a number, e.g. "Name_2"
        private static void AddUnique(Dictionary<string, string?> result, string name, string? value)
        {
            var key = name;

            for (int number = 2; result.ContainsKey(key); number++)
            {
                key = $"{name}_{number}";
            }

            result[key] = value;
        }

        private static T? Safe<T>(Func<T> function)
        {
            try
            {
                return function();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return default;
            }
        }

        // E.g. "Archive-Security-2026-10-01-08-15-30-123.evtx"
        [GeneratedRegex(@"^Archive-(.+)-\d{4}-\d{2}-\d{2}-\d{2}-\d{2}-\d{2}-\d{3}\.evtx$", RegexOptions.IgnoreCase)]
        private static partial Regex RegExArchiveFileName();
    }
}
