using System.Diagnostics;

using cysirt.foundation;

using static cysirt.kraken.core.ICyCoreConfiguration;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Records how each data set of a run was collected, saved as last data set: without it, the run was interrupted.
    /// </summary>
    internal sealed class CyCollectionRecord : IDisposable
    {
        public const string DataName = "collection";

        // E.g. hundreds of files that do not exist anymore
        private const int MaximumMessages = 100;

        private static class Status
        {
            public const string Collected = "Collected";
            public const string Empty = "Empty";
            public const string Failed = "Failed";
            public const string NotSelected = "NotSelected";
        }

        private readonly object _lock = new();
        private readonly List<CyDataCollection> _entries = [];
        private readonly HashSet<string> _messages = new(StringComparer.Ordinal);
        private readonly Stopwatch _timer = new();
        private readonly IDisposable _observer;

        private CyDataCollection? _current;

        public CyCollectionRecord()
        {
            _observer = CyLog.Observe(CyLog.LogLevel.Warning | CyLog.LogLevel.Error, OnLog);
        }

        /// <summary>
        /// Adds a data set, called in the order of the collection.
        /// </summary>
        public void Add(string dataSet, bool selected)
        {
            lock (_lock)
            {
                _entries.Add(new CyDataCollection { DataSet = dataSet, Status = selected ? Status.Failed : Status.NotSelected });
            }
        }

        public void Start(string dataSet, string[]? arguments)
        {
            lock (_lock)
            {
                _messages.Clear();
                _timer.Restart();

                _current = _entries.Find(entry => entry.DataSet == dataSet);

                if (_current != null)
                {
                    _current.Arguments = arguments;
                    _current.StartTime = DateTimeOffset.UtcNow.ToStringIso();
                }
            }
        }

        /// <param name="container">Null if the collection failed or the data could not be saved.</param>
        public void Complete(ICyDataContainer? container)
        {
            lock (_lock)
            {
                if (_current is not { } entry)
                {
                    return;
                }

                _current = null;

                // Most collectors log the reason and return no data
                entry.Status = container == null ? Status.Failed
                    : !container.IsEmpty() ? Status.Collected
                    : entry.MessageCount > 0 ? Status.Failed
                    : Status.Empty;

                entry.EntryCount = container?.GetCount();
                entry.DurationSeconds = Math.Round(_timer.Elapsed.TotalSeconds, 3);
                entry.Messages = _messages.Count > 0 ? [.. _messages] : null;
            }
        }

        public ICyDataContainer ToContainer()
        {
            lock (_lock)
            {
                return new CyDataContainer<List<ICyDataCollection>>
                {
                    Name = DataName,
                    Data = [.. _entries]
                };
            }
        }

        /// <summary>
        /// Arguments of a data set in the spelling of the command line, null for the default settings.
        /// </summary>
        public static string[]? GetArguments(ICyCoreConfiguration config, CollectOption dataSet)
        {
            var arguments = new List<string>();

            if (dataSet == CollectOption.EventLog && config.EventLogArguments.HasFlag(EventLogArgument.IncludeMessage))
            {
                arguments.Add("include-message");
            }

            var connectionArguments = dataSet switch
            {
                CollectOption.TcpConnection => config.TcpConnectionArguments,
                CollectOption.UdpConnection => config.UdpConnectionArguments,
                _ => ConnectionArgument.None
            };

            if (connectionArguments.HasFlag(ConnectionArgument.ResolveHostNames))
            {
                arguments.Add("resolve-hosts");
            }

            if (!config.HasFileObjects(dataSet))
            {
                arguments.Add("no-file-object");
            }

            var days = dataSet switch
            {
                CollectOption.BrowserHistory => config.BrowserHistoryDays,
                CollectOption.EventLog => config.EventLogDays,
                CollectOption.Prefetch => config.PrefetchDays,
                CollectOption.UsnJournal => config.UsnJournalDays,
                _ => null
            };

            if (days != null)
            {
                arguments.Add(FormattableString.Invariant($"days={days}"));
            }

            return arguments.Count > 0 ? [.. arguments] : null;
        }

        public void Dispose() => _observer.Dispose();

        // The scope is the running data set
        private void OnLog(CyLog.LogLevel logLevel, string? scope, string message)
        {
            lock (_lock)
            {
                if (_current == null || scope != _current.DataSet)
                {
                    return;
                }

                _current.MessageCount++;

                if (_messages.Count < MaximumMessages)
                {
                    _messages.Add(message);
                }
            }
        }
    }
}
