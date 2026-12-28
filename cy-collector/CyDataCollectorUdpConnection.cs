using System.Diagnostics;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the UDP endpoints with their owning processes.
    /// </summary>
    internal class CyDataCollectorUdpConnection : ICyDataCollector
    {
        private const string DataName = "udp-connection";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resolveHostNames = (coreConfiguration.UdpConnectionArguments & ICyCoreConfiguration.ConnectionArgument.ResolveHostNames) != 0;

            var resultCollection = new List<ICyDataUdpConnection>();

            try
            {
                using var connection = new CyWmiConnection(CyExtensionWmi.NamespaceStandardCimv2);

                foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_NetUDPEndpoint", CyCancellation.Token))
                {
                    using var _ = item;

                    var resultData = new CyDataUdpConnection()
                    {
                        LocalAddress = item["LocalAddress"]?.ToString(),
                        LocalPort = Convert.ToUInt16(item["LocalPort"]),
                        Process = CyDataCollectorProcess.CollectReference(Convert.ToUInt32(item["OwningProcess"])),
                        CreationTime = CyExtensionWmi.ToDateTimeOffset(item["CreationTime"])?.ToStringIso()
                    };

                    if (resolveHostNames)
                    {
                        resultData.LocalHostName = CyExtensionDns.GetHostName(resultData.LocalAddress);
                    }

                    resultCollection.Add(resultData);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataUdpConnection>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }
    }
}
