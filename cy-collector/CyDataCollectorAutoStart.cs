using System.Diagnostics;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects auto-start entries like Sysinternals Autoruns and further ones, for the machine and all user profiles.
    /// </summary>
    internal class CyDataCollectorAutoStart : ICyDataCollector
    {
        private const string DataName = "auto-start";

        public string Name => DataName;

        private static readonly CyDataCollectorAutoStartCategory[] Categories =
        [
            new CyDataCollectorAutoStartLogon(),
            new CyDataCollectorAutoStartExplorer(),
            new CyDataCollectorAutoStartInternetExplorer(),
            new CyDataCollectorAutoStartScheduledTasks(),
            new CyDataCollectorAutoStartServices(),
            new CyDataCollectorAutoStartDrivers(),
            new CyDataCollectorAutoStartCodecs(),
            new CyDataCollectorAutoStartBootExecute(),
            new CyDataCollectorAutoStartImageHijacks(),
            new CyDataCollectorAutoStartAppInit(),
            new CyDataCollectorAutoStartKnownDlls(),
            new CyDataCollectorAutoStartWinlogon(),
            new CyDataCollectorAutoStartWinsock(),
            new CyDataCollectorAutoStartPrintMonitors(),
            new CyDataCollectorAutoStartLsaProviders(),
            new CyDataCollectorAutoStartNetworkProviders(),
            new CyDataCollectorAutoStartWmi(),
            new CyDataCollectorAutoStartOffice(),
            new CyDataCollectorAutoStartPackagedApps(),

            // Not in Autoruns
            new CyDataCollectorAutoStartTimeProviders(),
            new CyDataCollectorAutoStartNetshHelpers(),
            new CyDataCollectorAutoStartPowerShellProfiles(),
            new CyDataCollectorAutoStartBitsJobs(),
            new CyDataCollectorAutoStartBrowserExtensions()
        ];

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            using var context = new CyDataCollectorAutoStartContext(coreConfiguration);

            CyLog.Information($"Collecting {DataName} data of user profiles (profiles: {context.Users.Count}, accessible: {context.Users.Count(user => user.Hive != null)}, users: {string.Join(", ", context.Users.Where(user => user.Hive != null).Select(user => $"\"{user.Name}\""))})");

            foreach (var category in Categories)
            {
                CyCancellation.ThrowIfRequested();

                var entriesBefore = context.Entries.Count;
                var categoryTimer = Stopwatch.StartNew();

                try
                {
                    category.Collect(context);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of {DataName} category \"{category.Name}\" failed (reason: \"{e.ToMessage()}\")");
                }

                CyLog.Debug($"Collection of {DataName} category \"{category.Name}\" completed (entries: {context.Entries.Count - entriesBefore}, duration: \"{categoryTimer.ToDuration()}\")");
            }

            var container = new CyDataContainer<List<ICyDataAutoStartEntry>>
            {
                Name = DataName,
                Data = context.Entries.Count > 0 ? [.. context.Entries] : null
            };

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\", entries: {context.Entries.Count})");

            return container;
        }
    }
}
