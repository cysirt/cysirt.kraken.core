using System.Diagnostics;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the entries of the DNS client cache.
    /// </summary>
    internal class CyDataCollectorDnsCache : ICyDataCollector
    {
        private const string DataName = "dns-cache";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataDnsCache>();

            try
            {
                using var connection = new CyWmiConnection(CyExtensionWmi.NamespaceStandardCimv2);

                foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_DNSClientCache", CyCancellation.Token))
                {
                    using var _ = item;

                    var resultData = new CyDataDnsCache()
                    {
                        Entry = item["Entry"]?.ToString(),
                        Name = item["Name"]?.ToString(),
                        Data = item["Data"]?.ToString(),
                        Section = GetSectionName(item["Section"]),
                        Status = GetStatusName(item["Status"]),
                        TimeToLive = Convert.ToUInt32(item["TimeToLive"]),
                        Type = GetTypeName(item["Type"])
                    };

                    resultCollection.Add(resultData);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            // Without administrative privileges, Windows returns no entries instead of an error
            if (resultCollection.Count == 0 && !CyPrivileges.IsAdministrator())
            {
                CyLog.Warning($"No {DataName} entries returned, administrative privileges required");
            }

            var container = new CyDataContainer<List<ICyDataDnsCache>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static string? GetSectionName(object? value)
        {
            uint section = Convert.ToUInt32(value);

            return section switch
            {
                1 => string.Format("Answer ({0})", section),
                2 => string.Format("Authority ({0})", section),
                3 => string.Format("Additional ({0})", section),
                _ => value?.ToString(),
            };
        }

        private static string? GetStatusName(object? value)
        {
            uint status = Convert.ToUInt32(value);

            return status switch
            {
                0 => string.Format("Success ({0})", status),
                9003 => string.Format("NotExist ({0})", status),
                9501 => string.Format("NoRecords ({0})", status),
                9701 => string.Format("RecordDoesNotExist ({0})", status),
                _ => value?.ToString()
            };
        }

        private static string? GetTypeName(object? value)
        {
            uint type = Convert.ToUInt32(value);

            return type switch
            {
                1 => string.Format("A ({0})", type),
                2 => string.Format("NS ({0})", type),
                5 => string.Format("CNAME ({0})", type),
                6 => string.Format("SOA ({0})", type),
                12 => string.Format("PTR ({0})", type),
                15 => string.Format("MX ({0})", type),
                28 => string.Format("AAAA ({0})", type),
                33 => string.Format("SRV ({0})", type),
                _ => value?.ToString()
            };
        }
    }
}
