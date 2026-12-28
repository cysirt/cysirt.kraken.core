using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Microsoft.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the metadata of the collection run (id, time, user, machine).
    /// </summary>
    internal class CyDataCollectorMeta : ICyDataCollector
    {
        private const string DataName = "meta";

        public string Name => DataName;

        internal CyDataCollectorMeta() {}

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            ICyDataContainer? container;

            try
            {
                var now = DateTimeOffset.UtcNow;
                var timeZone = TimeZoneInfo.Local;
                var utcOffset = timeZone.GetUtcOffset(now);

                var resultData = new CyDataMeta
                {
                    Guid = Guid.Parse("666d" + Guid.NewGuid().ToString()[4..]),
                    DateTime = now.ToStringIso(),
                    TimeZone = timeZone.Id,
                    UtcOffset = (utcOffset < TimeSpan.Zero ? "-" : "+") + utcOffset.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                    User = Environment.UserName,
                    Administrator = CyPrivileges.IsAdministrator(),
                    Domain = Environment.UserDomainName,
                    Machine = Environment.MachineName,
                    Privileges = CyPrivileges.GetEnabledPrivileges() is { Length: > 0 } privileges ? privileges : null,
                    ToolVersion = Assembly.GetEntryAssembly()?.GetName().Version is { } version ? $"{version.Major}.{version.Minor}.{version.Build}" : null
                };

                ReadOperatingSystem(resultData);
                ReadLastAccessTimeUpdates(resultData);

                container = new CyDataContainer<ICyDataMeta>
                {
                    Name = DataName,
                    Data = resultData
                };
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");

                return null;
            }

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static void ReadOperatingSystem(CyDataMeta resultData)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);
                using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false);

                if (key == null)
                {
                    return;
                }

                var build = key.GetValue("CurrentBuildNumber") as string;
                var productName = key.GetValue("ProductName") as string;

                // Windows 11 still reports "Windows 10" as product name, it is identified by the build number
                if (productName != null && int.TryParse(build, out var buildNumber) && buildNumber >= 22000)
                {
                    productName = productName.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
                }

                resultData.OperatingSystem = productName;
                resultData.OperatingSystemVersion = key.GetValue("DisplayVersion") as string;
                resultData.OperatingSystemBuild = key.GetValue("CurrentMajorVersionNumber") is int major && key.GetValue("CurrentMinorVersionNumber") is int minor
                    ? $"{major}.{minor}.{build}.{key.GetValue("UBR")}"
                    : Environment.OSVersion.Version.ToString();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the operating system version failed (reason: \"{e.ToMessage()}\")");
            }
        }

        // NtfsDisableLastAccessUpdate: 0/1 set by the user, 0x80000002/0x80000003 managed by the system, bit 0 means disabled
        private static void ReadLastAccessTimeUpdates(CyDataMeta resultData)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);
                using var key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem", false);

                if (key?.GetValue("NtfsDisableLastAccessUpdate") is not int value)
                {
                    return;
                }

                var setting = unchecked((uint)value);

                resultData.LastAccessTimeUpdateSetting = $"0x{setting.ToString("X8", CultureInfo.InvariantCulture)}";
                resultData.LastAccessTimeUpdates = (setting & 1) != 0 ? "Disabled" : "Enabled";

                CyLog.Information($"Last access time updates of NTFS: {resultData.LastAccessTimeUpdates} (setting: {resultData.LastAccessTimeUpdateSetting})");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the last access time setting failed (reason: \"{e.ToMessage()}\")");
            }
        }
    }
}
