using System.Diagnostics;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Runs the data collectors one after another in the order of volatility.
    /// </summary>
    public sealed class CyCore : ICyCore, IDisposable
    {
        #region Private Fields

        private const string LogScope = "core";

        private readonly ICyCoreConfiguration _config;
        private readonly SemaphoreSlim _executionSemaphore;
        private volatile bool _disposed;

        private string? _running;
        private int _completed;
        private int _total;

        private CyStorage? _storage;
        private string? _outputDirectory;
        private bool _createdOutputDirectory;

        #endregion

        #region Constructor and Factory

        private CyCore(ICyCoreConfiguration config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _executionSemaphore = new SemaphoreSlim(1, 1);
        }

        public static ICyCore Create(ICyCoreConfiguration config)
        {
            ArgumentNullException.ThrowIfNull(config);

            return new CyCore(config);
        }

        #endregion

        #region Public Methods

        public CyCoreResult Invoke()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            try
            {
                return InvokeAsync().GetAwaiter().GetResult();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Error($"Synchronous invocation failed (reason: \"{e.ToMessage()}\")");
                return CyCoreResult.NotCompleted;
            }
        }

        public async Task<CyCoreResult> InvokeAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            await _executionSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            // For the collectors and their helpers, also in the tasks of the run
            CyCancellation.Set(cancellationToken);

            // Each collector replaces it with its own name while it runs
            using var scope = CyLog.BeginScope(LogScope);

            try
            {
                var result = await RunAsync(cancellationToken).ConfigureAwait(false);

                if (result.Cancelled)
                {
                    RemoveOutput();
                }
                else
                {
                    await CompleteStorageAsync().ConfigureAwait(false);
                }

                return result;
            }
            finally
            {
                _executionSemaphore.Release();
            }
        }

        #endregion

        #region Private Methods

        private async Task<CyCoreResult> RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (!await PrepareEnvironmentAsync(cancellationToken).ConfigureAwait(false))
                {
                    return CyCoreResult.NotCompleted;
                }

                using var record = new CyCollectionRecord();

                var collectors = PrepareCollectors(record);

                return await ExecuteCollectorsAsync(collectors, record, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                CyLog.Warning("Data collection was cancelled before the collectors started");
                return new CyCoreResult(false, 0, 0, Cancelled: true);
            }
            catch (Exception e)
            {
                CyLog.Error($"Data collection failed with an unexpected error (reason: \"{e.ToMessage()}\")");
                return CyCoreResult.NotCompleted;
            }
        }

        private async Task<bool> PrepareEnvironmentAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Run(() =>
                {
                    ClearCaches();
                    CheckEnvironment();
                    EnablePrivileges();
                    SetProcessPriority();

                    _storage = CyStorage.Create(_config, CreateOutputEnvironment());
                }, cancellationToken).ConfigureAwait(false);

                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                CyLog.Error($"Environment preparation failed (reason: \"{e.ToMessage()}\")");
                return false;
            }
        }

        // Files can change between two runs in the same process (e.g. the UI)
        private static void ClearCaches()
        {
            CyCacheFile.Clear();
            CyCacheFileKind.Clear();
            CyCacheModule.Clear();
            CyCachePrefetchVolume.Clear();
            CyCacheUsnJournalDirectory.Clear();
            CyFileForensic.Clear();
        }

        private static void CheckEnvironment()
        {
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            {
                throw new NotSupportedException("The 32-bit version cannot run on a 64-bit operating system, use the 64-bit version");
            }
        }

        // Before the collectors start, so all see the same privileges
        private static void EnablePrivileges()
        {
            if (!CyPrivileges.IsAdministrator())
            {
                CyLog.Information("Running without administrative privileges, some data collection features may be limited");
                return;
            }

            string[] privileges = [CyPrivileges.DebugPrivilege, CyPrivileges.SecurityPrivilege, CyPrivileges.BackupPrivilege];

            var failed = privileges.Where(privilege => !CyPrivileges.EnablePrivilege(privilege)).ToArray();

            if (failed.Length == 0)
            {
                CyLog.Information($"Privileges enabled (privileges: {string.Join(", ", privileges)})");
            }
            else
            {
                CyLog.Warning($"Enabling of privileges failed, collected data may be incomplete (privileges: {string.Join(", ", failed)})");
            }
        }

        private void SetProcessPriority()
        {
            try
            {
                using var currentProcess = Process.GetCurrentProcess();
                currentProcess.PriorityClass = _config.ProcessPriority;
                CyLog.Information($"Process priority set to {_config.ProcessPriority}");
            }
            catch (Exception e)
            {
                CyLog.Warning($"Setting process priority to {_config.ProcessPriority} failed (reason: \"{e.ToMessage()}\")");
            }
        }

        /// <returns>The full path of the output directory.</returns>
        private string CreateOutputEnvironment()
        {
            if (string.IsNullOrWhiteSpace(_config.OutputDirectory))
            {
                throw new ArgumentException("Output directory must be specified and cannot be empty", nameof(_config.OutputDirectory));
            }

            try
            {
                var directoryPath = Path.IsPathFullyQualified(_config.OutputDirectory)
                    ? _config.OutputDirectory
                    : Path.Combine(Environment.CurrentDirectory, _config.OutputDirectory);

                // Removed on a cancel only if this run created it
                _createdOutputDirectory = !Directory.Exists(directoryPath);

                var directoryInfo = Directory.CreateDirectory(directoryPath);

                _outputDirectory = directoryInfo.FullName;

                // Writable
                var testFilePath = Path.Combine(directoryInfo.FullName, $".cysirt.kraken_{Guid.NewGuid():N}");
                File.WriteAllText(testFilePath, "cysirt.kraken");
                File.Delete(testFilePath);

                CyLog.Information($"Output directory \"{directoryInfo.FullName}\" created and verified");

                return directoryInfo.FullName;
            }
            catch (Exception e)
            {
                throw new UnauthorizedAccessException($"Creation of output directory \"{_config.OutputDirectory}\" failed: {e.ToMessage()}", e);
            }
        }

        // Cancelled: nothing of the run stays, files that were there before are not touched
        private void RemoveOutput()
        {
            CyLog.Section();

            if (_storage is { } storage)
            {
                _storage = null;

                try
                {
                    storage.Remove();
                }
                catch (Exception e)
                {
                    CyLog.Error($"Removal of the output failed (reason: \"{e.ToMessage()}\")");
                }
                finally
                {
                    storage.Dispose();
                }
            }

            // Not recursive: a log file of the caller can still be in it
            if (_createdOutputDirectory && _outputDirectory != null)
            {
                try
                {
                    if (Directory.Exists(_outputDirectory) && !Directory.EnumerateFileSystemEntries(_outputDirectory).Any())
                    {
                        Directory.Delete(_outputDirectory);
                        CyLog.Information($"Output directory \"{_outputDirectory}\" removed");
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    CyLog.Warning($"Removal of output directory \"{_outputDirectory}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
        }

        private async Task CompleteStorageAsync()
        {
            if (_storage is not { } storage)
            {
                return;
            }

            _storage = null;

            try
            {
                CyLog.Section();

                await storage.CompleteAsync().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                CyLog.Error($"Completion of the output failed (reason: \"{e.ToMessage()}\")");
            }
            finally
            {
                storage.Dispose();
            }
        }

        // Order of volatility (RFC 3227): volatile data first
        private static readonly (ICyCoreConfiguration.CollectOption Option, Func<ICyDataCollector> Create)[] CollectorOrder =
        [
            (ICyCoreConfiguration.CollectOption.TcpConnection, () => new CyDataCollectorTcpConnection()),
            (ICyCoreConfiguration.CollectOption.UdpConnection, () => new CyDataCollectorUdpConnection()),
            (ICyCoreConfiguration.CollectOption.Process, () => new CyDataCollectorProcess()),
            (ICyCoreConfiguration.CollectOption.DnsCache, () => new CyDataCollectorDnsCache()),
            (ICyCoreConfiguration.CollectOption.NetworkConfiguration, () => new CyDataCollectorNetworkConfiguration()),
            (ICyCoreConfiguration.CollectOption.LogonSession, () => new CyDataCollectorLogonSession()),
            (ICyCoreConfiguration.CollectOption.Service, () => new CyDataCollectorService()),
            (ICyCoreConfiguration.CollectOption.Driver, () => new CyDataCollectorDriver()),
            (ICyCoreConfiguration.CollectOption.UserAccount, () => new CyDataCollectorUserAccount()),
            (ICyCoreConfiguration.CollectOption.SecurityConfiguration, () => new CyDataCollectorSecurityConfiguration()),
            (ICyCoreConfiguration.CollectOption.UsbDevice, () => new CyDataCollectorUsbDevice()),
            (ICyCoreConfiguration.CollectOption.AutoStart, () => new CyDataCollectorAutoStart()),
            (ICyCoreConfiguration.CollectOption.ApplicationCompatibilityCache, () => new CyDataCollectorApplicationCompatibilityCache()),
            (ICyCoreConfiguration.CollectOption.AmCache, () => new CyDataCollectorAmCache()),
            (ICyCoreConfiguration.CollectOption.Prefetch, () => new CyDataCollectorPrefetch()),
            (ICyCoreConfiguration.CollectOption.UserActivity, () => new CyDataCollectorUserActivity()),
            (ICyCoreConfiguration.CollectOption.BrowserHistory, () => new CyDataCollectorBrowserHistory()),
            (ICyCoreConfiguration.CollectOption.EventLog, () => new CyDataCollectorEventLog()),
            (ICyCoreConfiguration.CollectOption.UsnJournal, () => new CyDataCollectorUsnJournal())
        ];

        private List<(ICyDataCollector Collector, string[]? Arguments)> PrepareCollectors(CyCollectionRecord record)
        {
            var meta = new CyDataCollectorMeta();
            var collectors = new List<(ICyDataCollector Collector, string[]? Arguments)> { (meta, null) };

            record.Add(meta.Name, selected: true);

            var collectOptions = _config.CollectOptions;

            foreach (var (option, create) in CollectorOrder)
            {
                try
                {
                    var collector = create();

                    var selected = collectOptions.HasFlag(option);

                    record.Add(collector.Name, selected);

                    if (!selected)
                    {
                        continue;
                    }

                    collectors.Add((collector, CyCollectionRecord.GetArguments(_config, option)));
                    CyLog.Debug($"Added collector for {option}");
                }
                catch (Exception e)
                {
                    CyLog.Warning($"Initialization of collector for {option} failed (reason: \"{e.ToMessage()}\")");
                }
            }

            CyLog.Information($"Prepared {collectors.Count} data collectors for execution (order: {string.Join(", ", collectors.Select(item => item.Collector.Name))})");
            return collectors;
        }

        private async Task<CyCoreResult> ExecuteCollectorsAsync(
            IReadOnlyList<(ICyDataCollector Collector, string[]? Arguments)> collectors,
            CyCollectionRecord record,
            CancellationToken cancellationToken)
        {
            if (collectors.Count == 0)
            {
                CyLog.Warning("No collectors available for execution");
                return CyCoreResult.NotCompleted;
            }

            var results = new List<bool>();

            _total = collectors.Count;
            _completed = 0;
            _running = null;

            CyLog.Section();

            try
            {
                foreach (var (collector, arguments) in collectors)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    record.Start(collector.Name, arguments);
                    results.Add(await ExecuteCollectorAsync(collector, record, cancellationToken).ConfigureAwait(false));
                }

                cancellationToken.ThrowIfCancellationRequested();

                await SaveRecordAsync(record).ConfigureAwait(false);

                var successCount = results.Count(r => r);
                var failureCount = results.Count - successCount;

                CyLog.Information($"Data collection completed (succeeded: {successCount}, failed: {failureCount}, total: {collectors.Count})");

                return new CyCoreResult(true, successCount, failureCount);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                var successCount = results.Count(r => r);

                CyLog.Warning($"Data collection cancelled (succeeded until then: {successCount}, failed: {results.Count - successCount}, total: {collectors.Count})");
                return new CyCoreResult(false, successCount, results.Count - successCount, Cancelled: true);
            }
            catch (Exception e)
            {
                CyLog.Error($"Collector execution failed with an unexpected error (reason: \"{e.ToMessage()}\")");
                return CyCoreResult.NotCompleted;
            }
        }

        // Not counted as collector, the result of the run does not depend on it
        private async Task SaveRecordAsync(CyCollectionRecord record)
        {
            if (_storage is not { } storage)
            {
                return;
            }

            using var scope = CyLog.BeginScope(CyCollectionRecord.DataName);

            try
            {
                await storage.SaveAsync(record.ToContainer()).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                CyLog.Error($"Saving the record of the collection failed (reason: \"{e.ToMessage()}\")");
            }

            CyLog.Section();
        }

        private async Task<bool> ExecuteCollectorAsync(ICyDataCollector collector, CyCollectionRecord record, CancellationToken cancellationToken)
        {
            using var scope = CyLog.BeginScope(collector.Name);

            var collectorName = collector.GetType().Name;
            var stopwatch = Stopwatch.StartNew();

            // Null if the data set failed
            ICyDataContainer? collected = null;

            _running = collector.Name;
            ReportProgress();

            try
            {
                CyLog.Debug($"Starting data collection with \"{collectorName}\"");

                var container = await Task.Run(() => collector.Collect(_config), cancellationToken).ConfigureAwait(false);

                if (container != null && _storage != null)
                {
                    CyLog.Section();

                    var complete = await _storage.SaveAsync(container).ConfigureAwait(false);

                    collected = container;

                    return complete;
                }
                else
                {
                    CyLog.Warning($"Collector \"{collectorName}\" returned null or empty data container");
                    return false;
                }
            }
            // The run stops, its output is removed
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                CyLog.Information($"Data collection with \"{collectorName}\" cancelled (duration: \"{stopwatch.ToDuration()}\")");
                throw;
            }
            catch (Exception e)
            {
                CyLog.Error($"Data collection with \"{collectorName}\" failed (duration: \"{stopwatch.ToDuration()}\", reason: \"{e.ToMessage()}\")");
                return false;
            }
            finally
            {
                stopwatch.Stop();
                record.Complete(collected);

                _running = null;
                _completed++;
                ReportProgress();

                CyLog.Section();
            }
        }

        private void ReportProgress()
        {
            if (_config.Progress is not { } progress)
            {
                return;
            }

            try
            {
                progress.Report(new CyCoreProgress(_completed, _total, _running));
            }
            catch (Exception e)
            {
                CyLog.Debug($"Reporting the progress failed (reason: \"{e.ToMessage()}\")");
            }
        }

        #endregion

        #region IDisposable Implementation

        public void Dispose()
        {
            if (_disposed)
                return;

            _storage?.Dispose();
            _executionSemaphore?.Dispose();
            _disposed = true;
        }

        #endregion
    }
}
