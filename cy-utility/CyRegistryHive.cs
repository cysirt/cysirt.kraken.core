using System.Runtime.InteropServices.ComTypes;
using System.Security;
using System.Text;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;

using cysirt.foundation;

using OfflineHive = global::Registry.RegistryHiveOnDemand;
using OfflineKey = global::Registry.Abstractions.RegistryKey;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Read-only registry key, either from the live registry or from an offline hive file.
    /// </summary>
    internal interface ICyRegistryKey : IDisposable
    {
        /// <summary>Display path, e.g. "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run".</summary>
        string Path { get; }

        DateTimeOffset? LastWriteTime { get; }

        IReadOnlyList<string> GetSubKeyNames();

        IReadOnlyList<string> GetValueNames();

        /// <summary>
        /// string (REG_EXPAND_SZ not expanded), string[], byte[], int or long; null if it does not exist. Empty name or null
        /// is the default value.
        /// </summary>
        object? GetValue(string? name);

        ICyRegistryKey? OpenSubKey(string path);
    }

    /// <summary>
    /// A registry hive, live or offline.
    /// </summary>
    internal sealed class CyRegistryHive : IDisposable
    {
        private readonly RegistryKey? _liveRoot;
        private readonly OfflineHive? _offlineHive;

        private CyRegistryHive(string name, RegistryKey? liveRoot, OfflineHive? offlineHive)
        {
            Name = name;
            _liveRoot = liveRoot;
            _offlineHive = offlineHive;
        }

        /// <summary>E.g. "HKLM" or "HKU\S-1-5-21-...".</summary>
        public string Name { get; }

        /// <summary>Takes over the ownership of the key.</summary>
        public static CyRegistryHive Live(string name, RegistryKey root) => new(name, root, null);

        /// <summary>
        /// Reads a hive file without loading it into the registry, with the changes that are only in its transaction logs.
        /// </summary>
        public static CyRegistryHive Offline(string name, string fileName)
        {
            var rawBytes = ReadFile(fileName);

            if (CyRegistryTransactionLog.IsDirty(rawBytes) && ApplyTransactionLogs(rawBytes, fileName) is { } offlineHive)
            {
                return new CyRegistryHive(name, null, offlineHive);
            }

            return new CyRegistryHive(name, null, new OfflineHive(rawBytes, fileName));
        }

        // Null if the hive file has to be used as it is
        private static OfflineHive? ApplyTransactionLogs(byte[] rawBytes, string fileName)
        {
            var entries = 0;
            var isComplete = true;
            OfflineHive? offlineHive = null;

            try
            {
                var logs = new List<byte[]>();

                foreach (var logFile in new[] { fileName + ".LOG1", fileName + ".LOG2" })
                {
                    if (File.Exists(logFile) && ReadFile(logFile) is { Length: > 0 } log)
                    {
                        logs.Add(log);
                    }
                }

                var result = CyRegistryTransactionLog.Apply(rawBytes, logs);

                if (result.Entries > 0)
                {
                    offlineHive = new OfflineHive(result.Hive, fileName);

                    // Readable
                    if (offlineHive.GetKey(string.Empty)?.SubKeys == null)
                    {
                        offlineHive = null;
                    }
                }

                entries = offlineHive != null ? result.Entries : 0;
                isComplete = offlineHive != null && result.IsComplete;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Applying the transaction logs of registry hive \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");

                (offlineHive, entries, isComplete) = (null, 0, false);
            }

            if (isComplete)
            {
                CyLog.Information($"Registry hive \"{fileName}\" was not closed properly, latest changes applied from its transaction logs (entries: {entries})");
            }
            else
            {
                CyLog.Warning($"Registry hive \"{fileName}\" was not closed properly, its latest changes may be missing (entries applied from its transaction logs: {entries})");
            }

            return offlineHive;
        }

        private static byte[] ReadFile(string fileName)
        {
            using var stream = CyFileForensic.OpenRead(fileName);

            var data = new byte[stream.Length];

            stream.ReadExactly(data);

            return data;
        }

        /// <summary>
        /// Opens a key relative to the root, null if it does not exist.
        /// </summary>
        public ICyRegistryKey? Open(string path)
        {
            path = path.Trim('\\');

            if (_liveRoot != null)
            {
                var key = OpenLive(_liveRoot, path, Combine(Name, path));

                return key != null ? new LiveKey(key, Combine(Name, path)) : null;
            }

            if (_offlineHive != null)
            {
                var key = _offlineHive.GetKey(path);

                return key != null ? new OfflineKeyAdapter(this, key, path) : null;
            }

            return null;
        }

        public void Dispose()
        {
            _liveRoot?.Dispose();
        }

        private static string Combine(string root, string path) => path.Length == 0 ? root : root + "\\" + path;

        // A key that is not accessible counts as missing
        private static RegistryKey? OpenLive(RegistryKey parent, string path, string displayPath)
        {
            try
            {
                return parent.OpenSubKey(path, false);
            }
            catch (Exception e) when (e is SecurityException or UnauthorizedAccessException)
            {
                CyLog.Debug($"Registry key \"{displayPath}\" not accessible (reason: \"{e.ToMessage()}\")");

                return null;
            }
        }

        private sealed class LiveKey(RegistryKey key, string path) : ICyRegistryKey
        {
            public string Path { get; } = path;

            public DateTimeOffset? LastWriteTime
            {
                get
                {
                    uint classLength = 0;

                    var result = PInvoke.RegQueryInfoKey(key.Handle, Span<char>.Empty, ref classLength, out _, out _, out _, out _, out _, out _, out _, out FILETIME lastWriteTime);

                    if (result != WIN32_ERROR.ERROR_SUCCESS)
                    {
                        return null;
                    }

                    long fileTime = ((long)lastWriteTime.dwHighDateTime << 32) | (uint)lastWriteTime.dwLowDateTime;

                    return fileTime > 0 ? DateTimeOffset.FromFileTime(fileTime).ToUniversalTime() : null;
                }
            }

            public IReadOnlyList<string> GetSubKeyNames() => key.GetSubKeyNames();

            public IReadOnlyList<string> GetValueNames() => key.GetValueNames();

            public object? GetValue(string? name) => key.GetValue(name ?? string.Empty, null, RegistryValueOptions.DoNotExpandEnvironmentNames);

            public ICyRegistryKey? OpenSubKey(string path)
            {
                var subKey = OpenLive(key, path, Path + "\\" + path);

                return subKey != null ? new LiveKey(subKey, Path + "\\" + path) : null;
            }

            public void Dispose() => key.Dispose();
        }

        private sealed class OfflineKeyAdapter(CyRegistryHive hive, OfflineKey key, string relativePath) : ICyRegistryKey
        {
            private const string DefaultValueName = "(default)";

            public string Path { get; } = Combine(hive.Name, relativePath);

            public DateTimeOffset? LastWriteTime => key.LastWriteTime?.ToUniversalTime();

            public IReadOnlyList<string> GetSubKeyNames() => key.SubKeys?.Select(subKey => subKey.KeyName).ToList() ?? [];

            public IReadOnlyList<string> GetValueNames() => key.Values?.Select(value => value.ValueName == DefaultValueName ? string.Empty : value.ValueName).ToList() ?? [];

            public object? GetValue(string? name)
            {
                var valueName = string.IsNullOrEmpty(name) ? DefaultValueName : name;
                var value = key.Values?.FirstOrDefault(item => string.Equals(item.ValueName, valueName, StringComparison.OrdinalIgnoreCase));

                if (value == null)
                {
                    return null;
                }

                return value.ValueType switch
                {
                    "RegSz" or "RegExpandSz" => value.ValueData?.TrimEnd('\0'),
                    "RegMultiSz" => DecodeMultiString(value.ValueDataRaw),
                    "RegDword" => int.TryParse(value.ValueData, out var dword) ? dword : (value.ValueDataRaw?.Length >= 4 ? BitConverter.ToInt32(value.ValueDataRaw, 0) : null),
                    "RegQword" => long.TryParse(value.ValueData, out var qword) ? qword : (value.ValueDataRaw?.Length >= 8 ? BitConverter.ToInt64(value.ValueDataRaw, 0) : null),
                    _ => value.ValueDataRaw
                };
            }

            public ICyRegistryKey? OpenSubKey(string path) => hive.Open(relativePath.Length == 0 ? path : relativePath + "\\" + path);

            public void Dispose()
            {
            }

            private static string[] DecodeMultiString(byte[]? raw)
            {
                if (raw == null || raw.Length == 0)
                {
                    return [];
                }

                return Encoding.Unicode.GetString(raw).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            }
        }
    }
}
