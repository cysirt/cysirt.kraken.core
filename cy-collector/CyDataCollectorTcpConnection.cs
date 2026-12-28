using System.Diagnostics;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the TCP connections and listening sockets with their owning processes.
    /// </summary>
    internal class CyDataCollectorTcpConnection : ICyDataCollector
    {
        private const string DataName = "tcp-connection";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resolveHostNames = (coreConfiguration.TcpConnectionArguments & ICyCoreConfiguration.ConnectionArgument.ResolveHostNames) != 0;

            var resultCollection = new List<ICyDataTcpConnection>();

            try
            {
                using var connection = new CyWmiConnection(CyExtensionWmi.NamespaceStandardCimv2);

                foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_NetTCPConnection", CyCancellation.Token))
                {
                    using var _ = item;

                    var resultData = new CyDataTcpConnection()
                    {
                        LocalAddress = item["LocalAddress"]?.ToString(),
                        LocalPort = Convert.ToUInt16(item["LocalPort"]),
                        RemoteAddress = item["RemoteAddress"]?.ToString(),
                        RemotePort = Convert.ToUInt16(item["RemotePort"]),
                        State = GetStateName(item["State"]),
                        Process = CyDataCollectorProcess.CollectReference(Convert.ToUInt32(item["OwningProcess"])),
                        CreationTime = CyExtensionWmi.ToDateTimeOffset(item["CreationTime"])?.ToStringIso()
                    };

                    if (resolveHostNames)
                    {
                        resultData.LocalHostName = CyExtensionDns.GetHostName(resultData.LocalAddress);
                        resultData.RemoteHostName = CyExtensionDns.GetHostName(resultData.RemoteAddress);
                    }

                    resultCollection.Add(resultData);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataTcpConnection>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static string? GetStateName(object? value)
        {
            ushort state = Convert.ToUInt16(value);

            return state switch
            {
                1 => "Closed",
                2 => "Listen",
                3 => "SynSent",
                4 => "SynReceived",
                5 => "Established",
                6 => "FinWait1",
                7 => "FinWait2",
                8 => "CloseWait",
                9 => "Closing",
                10 => "LastAck",
                11 => "TimeWait",
                12 => "DeleteTCB",
                100 => "Bound",
                _ => value?.ToString()
            };
        }
    }
}
