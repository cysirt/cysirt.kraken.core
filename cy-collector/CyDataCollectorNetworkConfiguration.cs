using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Networking.WinHttp;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the network configuration: adapters, routes, neighbor cache, hosts file, proxies and shares.
    /// </summary>
    internal class CyDataCollectorNetworkConfiguration : ICyDataCollector
    {
        private const string DataName = "network-configuration";

        private const string NamespaceCimv2 = @"\\.\ROOT\cimv2";
        private const string TcpipKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
        private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private const string InternetSettingsPolicyKey = @"Software\Policies\Microsoft\Windows\CurrentVersion\Internet Settings";

        // Flag of Win32_Share.Type
        private const uint AdministrativeShare = 0x80000000;

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultData = new CyDataNetworkConfiguration();

            using var machine = CyRegistryHive.Live("HKLM", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default));

            // The neighbor cache first, the most volatile part
            CollectPart("neighbor cache", () => resultData.Neighbors = ToArray(CollectNeighbors()));
            CollectPart("routes", () => resultData.Routes = ToArray(CollectRoutes()));
            CollectPart("network adapters", () => resultData.Adapters = ToArray(CollectAdapters()));
            CollectPart("host name", () =>
            {
                var properties = IPGlobalProperties.GetIPGlobalProperties();

                resultData.HostName = NullIfEmpty(properties.HostName);
                resultData.DomainName = NullIfEmpty(properties.DomainName);
            });
            CollectPart("hosts file", () => resultData.HostsFile = CollectHostsFile(machine));
            CollectPart("proxies", () => resultData.Proxies = ToArray(CollectProxies(machine)));
            CollectPart("shares", () => resultData.Shares = ToArray(CollectShares()));

            var container = new CyDataContainer<ICyDataNetworkConfiguration>
            {
                Name = DataName,
                Data = resultData
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (adapters: {resultData.Adapters?.Length ?? 0}, routes: {resultData.Routes?.Length ?? 0}, " +
                              $"neighbors: {resultData.Neighbors?.Length ?? 0}, hosts: {resultData.HostsFile?.Entries?.Length ?? 0}, proxies: {resultData.Proxies?.Length ?? 0}, " +
                              $"shares: {resultData.Shares?.Length ?? 0}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        // A failed part does not prevent the others
        private static void CollectPart(string name, Action collect)
        {
            CyCancellation.ThrowIfRequested();

            try
            {
                collect();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of the {name} failed (reason: \"{e.ToMessage()}\")");
            }
        }

        private static IEnumerable<ICyDataNetworkNeighbor> CollectNeighbors()
        {
            using var connection = new CyWmiConnection(CyExtensionWmi.NamespaceStandardCimv2);

            foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_NetNeighbor", CyCancellation.Token))
            {
                using var _ = item;

                yield return new CyDataNetworkNeighbor
                {
                    Address = item["IPAddress"] as string,
                    PhysicalAddress = NullIfEmpty(item["LinkLayerAddress"] as string),
                    State = GetNeighborState(item["State"]),
                    InterfaceIndex = ToInt32(item["InterfaceIndex"]),
                    InterfaceName = NullIfEmpty(item["InterfaceAlias"] as string)
                };
            }
        }

        private static IEnumerable<ICyDataNetworkRoute> CollectRoutes()
        {
            using var connection = new CyWmiConnection(CyExtensionWmi.NamespaceStandardCimv2);

            foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_NetRoute", CyCancellation.Token))
            {
                using var _ = item;

                yield return new CyDataNetworkRoute
                {
                    Destination = item["DestinationPrefix"] as string,
                    NextHop = item["NextHop"] as string,
                    InterfaceIndex = ToInt32(item["InterfaceIndex"]),
                    InterfaceName = NullIfEmpty(item["InterfaceAlias"] as string),
                    Metric = ToInt32(item["RouteMetric"]),
                    Protocol = GetRouteProtocol(item["Protocol"])
                };
            }
        }

        private static IEnumerable<ICyDataNetworkAdapter> CollectAdapters()
        {
            foreach (var item in NetworkInterface.GetAllNetworkInterfaces())
            {
                var adapter = new CyDataNetworkAdapter
                {
                    Name = item.Name,
                    Description = item.Description,
                    Id = item.Id,
                    Type = item.NetworkInterfaceType.ToString(),
                    Status = item.OperationalStatus.ToString(),
                    PhysicalAddress = item.GetPhysicalAddress().GetAddressBytes() is { Length: > 0 } bytes ? BitConverter.ToString(bytes) : null
                };

                try
                {
                    var properties = item.GetIPProperties();

                    adapter.Addresses = ToArray(properties.UnicastAddresses.Select(address => $"{address.Address}/{address.PrefixLength}"));
                    adapter.Gateways = ToArray(properties.GatewayAddresses.Select(address => address.Address.ToString()));
                    adapter.DnsServers = ToArray(properties.DnsAddresses.Select(address => address.ToString()));
                    adapter.DhcpServers = ToArray(properties.DhcpServerAddresses.Select(address => address.ToString()));
                    adapter.DnsSuffix = NullIfEmpty(properties.DnsSuffix);

                    if (item.Supports(NetworkInterfaceComponent.IPv4))
                    {
                        var version4 = properties.GetIPv4Properties();

                        adapter.InterfaceIndex = version4.Index;
                        adapter.DhcpEnabled = version4.IsDhcpEnabled;
                    }
                    else if (item.Supports(NetworkInterfaceComponent.IPv6))
                    {
                        adapter.InterfaceIndex = properties.GetIPv6Properties().Index;
                    }
                }
                catch (NetworkInformationException e)
                {
                    CyLog.Warning($"Reading the addresses of network adapter \"{item.Name}\" failed (reason: \"{e.ToMessage()}\")");
                }

                yield return adapter;
            }
        }

        private static CyDataNetworkHostsFile? CollectHostsFile(CyRegistryHive machine)
        {
            using var key = machine.Open(TcpipKey);

            var folder = key?.GetValue("DataBasePath") as string is { Length: > 0 } configured ? configured : @"%SystemRoot%\System32\drivers\etc";
            var path = Path.Combine(Environment.ExpandEnvironmentVariables(folder), "hosts");

            if (CyFileForensic.IsNetworkPath(path))
            {
                CyLog.Warning($"Hosts file \"{path}\" not collected, network path");

                return new CyDataNetworkHostsFile { Path = path };
            }

            if (!File.Exists(path))
            {
                return new CyDataNetworkHostsFile { Path = path };
            }

            var entries = new List<ICyDataNetworkHostsEntry>();
            var number = 0;

            using (var reader = new StreamReader(CyFileForensic.OpenRead(path)))
            {
                while (reader.ReadLine() is { } line)
                {
                    number++;

                    var parts = line.Split('#')[0].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

                    foreach (var hostName in parts.Skip(1))
                    {
                        entries.Add(new CyDataNetworkHostsEntry { Line = number, Address = parts[0], HostName = hostName });
                    }
                }
            }

            return new CyDataNetworkHostsFile
            {
                Path = path,
                LastModified = CyFileForensic.GetTimes(path).LastWriteTime.ToStringIso(),
                Entries = ToArray(entries)
            };
        }

        private static List<ICyDataNetworkProxy> CollectProxies(CyRegistryHive machine)
        {
            var proxies = new List<ICyDataNetworkProxy>();

            if (ReadWinHttpProxy() is { } winHttp)
            {
                proxies.Add(winHttp);
            }

            if (ReadInternetSettings(machine, InternetSettingsPolicyKey, "Policy", null) is { } machinePolicy)
            {
                proxies.Add(machinePolicy);
            }

            var users = CyUserProfile.OpenAll(machine, "Proxy settings", openClassesHive: false);

            try
            {
                foreach (var user in users)
                {
                    foreach (var (path, source) in new[] { (InternetSettingsPolicyKey, "Policy"), (InternetSettingsKey, "WinInet") })
                    {
                        if (user.Hive != null && ReadInternetSettings(user.Hive, path, source, user.Name) is { } proxy)
                        {
                            proxies.Add(proxy);
                        }
                    }
                }
            }
            finally
            {
                users.ForEach(user => user.Dispose());
            }

            return proxies;
        }

        private static unsafe CyDataNetworkProxy? ReadWinHttpProxy()
        {
            WINHTTP_PROXY_INFO info = default;

            if (!PInvoke.WinHttpGetDefaultProxyConfiguration(ref info))
            {
                return null;
            }

            try
            {
                return info.lpszProxy.Value == null ? null : new CyDataNetworkProxy
                {
                    Source = "WinHttp",
                    Enabled = info.dwAccessType == WINHTTP_ACCESS_TYPE.WINHTTP_ACCESS_TYPE_NAMED_PROXY,
                    Server = info.lpszProxy.ToString(),
                    Bypass = NullIfEmpty(info.lpszProxyBypass.ToString())
                };
            }
            finally
            {
                Marshal.FreeHGlobal((IntPtr)info.lpszProxy.Value);
                Marshal.FreeHGlobal((IntPtr)info.lpszProxyBypass.Value);
            }
        }

        /// <returns>Null without proxy settings.</returns>
        private static CyDataNetworkProxy? ReadInternetSettings(CyRegistryHive hive, string path, string source, string? user)
        {
            using var key = hive.Open(path);

            var server = NullIfEmpty(key?.GetValue("ProxyServer") as string);
            var autoConfigurationUrl = NullIfEmpty(key?.GetValue("AutoConfigURL") as string);

            return server == null && autoConfigurationUrl == null ? null : new CyDataNetworkProxy
            {
                Source = source,
                User = user,
                Enabled = autoConfigurationUrl != null || key!.GetValue("ProxyEnable") is int and not 0,
                Server = server,
                Bypass = NullIfEmpty(key!.GetValue("ProxyOverride") as string),
                AutoConfigurationUrl = autoConfigurationUrl
            };
        }

        private static IEnumerable<ICyDataNetworkShare> CollectShares()
        {
            using var connection = new CyWmiConnection(NamespaceCimv2);

            foreach (var item in connection.CreateQuery("SELECT * FROM Win32_Share", CyCancellation.Token))
            {
                using var _ = item;

                var type = item["Type"] as uint? ?? 0;

                yield return new CyDataNetworkShare
                {
                    Name = item["Name"] as string,
                    Path = NullIfEmpty(item["Path"] as string),
                    Description = NullIfEmpty(item["Description"] as string),
                    Type = (type & 0xFF) switch
                    {
                        0 => "Disk",
                        1 => "Printer",
                        2 => "Device",
                        3 => "Ipc",
                        var value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    },
                    Administrative = (type & AdministrativeShare) != 0
                };
            }
        }

        private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

        private static int? ToInt32(object? value) => value != null ? Convert.ToInt32(value) : null;

        private static T[]? ToArray<T>(IEnumerable<T> items) => items.ToArray() is { Length: > 0 } array ? array : null;

        private static string? GetNeighborState(object? value) => ToInt32(value) switch
        {
            0 => "Unreachable",
            1 => "Incomplete",
            2 => "Probe",
            3 => "Delay",
            4 => "Stale",
            5 => "Reachable",
            6 => "Permanent",
            _ => value?.ToString()
        };

        private static string? GetRouteProtocol(object? value) => ToInt32(value) switch
        {
            1 => "Other",
            2 => "Local",
            3 => "NetMgmt",
            4 => "Icmp",
            8 => "Rip",
            13 => "Ospf",
            14 => "Bgp",
            19 => "Dhcp",
            _ => value?.ToString()
        };
    }
}
