using System.Diagnostics;
using System.Security;
using Microsoft.Win32;
using Windows.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the settings of Microsoft Defender Antivirus and the Windows Firewall that attackers often change.
    /// </summary>
    internal class CyDataCollectorSecurityConfiguration : ICyDataCollector
    {
        private const string DataName = "security-configuration";

        private const string DefenderNamespace = @"\\.\ROOT\Microsoft\Windows\Defender";
        private const string DefenderKey = @"SOFTWARE\Microsoft\Windows Defender\Exclusions";
        private const string DefenderPolicyKey = @"SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions";

        private const string FirewallKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy";
        private const string FirewallPolicyKey = @"SOFTWARE\Policies\Microsoft\WindowsFirewall";

        private const string Local = "Local";
        private const string Policy = "Policy";

        // WBEM_E_NOT_FOUND, WBEM_E_INVALID_NAMESPACE, WBEM_E_INVALID_CLASS
        private static readonly int[] NotInstalled = [unchecked((int)0x80041002), unchecked((int)0x8004100E), unchecked((int)0x80041010)];

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultData = new CyDataSecurityConfiguration();

            using var machine = CyRegistryHive.Live("HKLM", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default));

            CollectPart("state of Microsoft Defender", () => resultData.Defender = CollectDefender());
            CollectPart("exclusions of Microsoft Defender", () => resultData.DefenderExclusions = ToArray(CollectExclusions()));
            CollectPart("firewall profiles", () => resultData.FirewallProfiles = ToArray(CollectFirewallProfiles(machine)));
            CollectPart("firewall rules", () => resultData.FirewallRules = ToArray(CollectFirewallRules(machine)));

            var container = new CyDataContainer<ICyDataSecurityConfiguration>
            {
                Name = DataName,
                Data = resultData
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (exclusions: {resultData.DefenderExclusions?.Length ?? 0}, " +
                              $"firewall rules: {resultData.FirewallRules?.Length ?? 0}, duration: \"{timer.ToDuration()}\")");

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

        private static CyDataDefender? CollectDefender()
        {
            try
            {
                using var connection = new CyWmiConnection(DefenderNamespace);

                foreach (var item in connection.CreateQuery("SELECT * FROM MSFT_MpComputerStatus", CyCancellation.Token))
                {
                    using var _ = item;

                    return new CyDataDefender
                    {
                        RunningMode = Read(item, "AMRunningMode") as string,
                        ServiceEnabled = Read(item, "AMServiceEnabled") as bool?,
                        AntivirusEnabled = Read(item, "AntivirusEnabled") as bool?,
                        RealTimeProtectionEnabled = Read(item, "RealTimeProtectionEnabled") as bool?,
                        OnAccessProtectionEnabled = Read(item, "OnAccessProtectionEnabled") as bool?,
                        BehaviorMonitorEnabled = Read(item, "BehaviorMonitorEnabled") as bool?,
                        DownloadProtectionEnabled = Read(item, "IoavProtectionEnabled") as bool?,
                        NetworkInspectionEnabled = Read(item, "NISEnabled") as bool?,
                        TamperProtected = Read(item, "IsTamperProtected") as bool?,
                        ProductVersion = Read(item, "AMProductVersion") as string,
                        EngineVersion = Read(item, "AMEngineVersion") as string,
                        SignatureVersion = Read(item, "AntivirusSignatureVersion") as string,
                        SignatureLastUpdated = ReadTime(item, "AntivirusSignatureLastUpdated"),
                        LastQuickScanTime = ReadTime(item, "QuickScanEndTime"),
                        LastFullScanTime = ReadTime(item, "FullScanEndTime")
                    };
                }
            }
            catch (CyWmiException e) when (NotInstalled.Contains(e.Result))
            {
                CyLog.Information("Microsoft Defender Antivirus is not installed");
            }

            return null;
        }

        // Older versions do not have all properties
        private static object? Read(CyWmiObject item, string name)
        {
            try
            {
                return item[name];
            }
            catch (CyWmiException)
            {
                return null;
            }
        }

        private static string? ReadTime(CyWmiObject item, string name) => CyExtensionWmi.ToDateTimeOffset(Read(item, name))?.ToStringIso();

        // The value names are the exclusions
        private static List<ICyDataDefenderExclusion> CollectExclusions()
        {
            var exclusions = new List<ICyDataDefenderExclusion>();
            var accessDenied = false;

            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);

            foreach (var (path, source) in new[] { (DefenderPolicyKey, Policy), (DefenderKey, Local) })
            {
                foreach (var (name, type) in new[] { ("Paths", "Path"), ("Extensions", "Extension"), ("Processes", "Process"), ("IpAddresses", "IpAddress") })
                {
                    try
                    {
                        using var hive = baseKey.OpenSubKey($@"{path}\{name}", false) is { } list ? CyRegistryHive.Live($@"HKLM\{path}\{name}", list) : null;
                        using var key = hive?.Open(string.Empty);

                        var lastModified = key?.LastWriteTime?.ToStringIso();

                        exclusions.AddRange((key?.GetValueNames() ?? []).Where(value => value.Length > 0).Select(value => new CyDataDefenderExclusion
                        {
                            Type = type,
                            Value = value,
                            Source = source,
                            LastModified = lastModified
                        }));
                    }
                    catch (Exception e) when (e is SecurityException or UnauthorizedAccessException)
                    {
                        accessDenied = true;
                    }
                }
            }

            if (accessDenied)
            {
                CyLog.Warning("Exclusions of Microsoft Defender not accessible, administrative privileges required");
            }

            return exclusions;
        }

        private static List<ICyDataFirewallProfile> CollectFirewallProfiles(CyRegistryHive machine)
        {
            var profiles = new List<ICyDataFirewallProfile>();

            foreach (var (path, source) in new[] { (FirewallPolicyKey, Policy), (FirewallKey, Local) })
            {
                // "StandardProfile" is the private profile, policies also use "PrivateProfile"
                foreach (var (keyName, name) in new[] { ("DomainProfile", "Domain"), ("StandardProfile", "Private"), ("PrivateProfile", "Private"), ("PublicProfile", "Public") })
                {
                    using var key = machine.Open($@"{path}\{keyName}");

                    if (key == null)
                    {
                        continue;
                    }

                    using var logging = key.OpenSubKey("Logging");

                    profiles.Add(new CyDataFirewallProfile
                    {
                        Name = name,
                        Source = source,
                        Enabled = key.GetValue("EnableFirewall") is int enabled ? enabled != 0 : null,
                        InboundAction = GetDefaultAction(key.GetValue("DefaultInboundAction")),
                        OutboundAction = GetDefaultAction(key.GetValue("DefaultOutboundAction")),
                        LogFile = logging?.GetValue("LogFilePath") as string
                    });
                }
            }

            return profiles;
        }

        private static string? GetDefaultAction(object? value) => value switch
        {
            0 => "Allow",
            1 => "Block",
            _ => null
        };

        private static List<ICyDataFirewallRule> CollectFirewallRules(CyRegistryHive machine)
        {
            var rules = new List<ICyDataFirewallRule>();
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);

            (string Path, string Source)[] locations =
            [
                ($@"{FirewallPolicyKey}\FirewallRules", Policy),
                ($@"{FirewallKey}\FirewallRules", Local),
                ($@"{FirewallKey}\RestrictedServices\AppIso\FirewallRules", "App"),
                ($@"{FirewallKey}\RestrictedServices\Configurable\System", "Service"),
                ($@"{FirewallKey}\RestrictedServices\Static\System", "Service")
            ];

            foreach (var (path, source) in locations)
            {
                using var key = machine.Open(path);

                foreach (var id in key?.GetValueNames() ?? [])
                {
                    CyCancellation.ThrowIfRequested();

                    if (key!.GetValue(id) is string rule && rule.StartsWith('v'))
                    {
                        rules.Add(ParseRule(id, rule, source, texts));
                    }
                }
            }

            return rules;
        }

        // "v2.31|Action=Allow|Active=TRUE|Dir=In|Protocol=6|LPort=80|LPort=443|App=...|Name=...|", some fields several times
        private static CyDataFirewallRule ParseRule(string id, string rule, string source, Dictionary<string, string> texts)
        {
            var fields = rule.Split('|')
                .Select(field => field.Split('=', 2))
                .Where(field => field.Length == 2 && field[1].Length > 0)
                .ToLookup(field => field[0], field => field[1], StringComparer.OrdinalIgnoreCase);

            string? First(string name) => fields[name].FirstOrDefault();
            string? All(params string[] names) => names.SelectMany(name => fields[name]).ToList() is { Count: > 0 } values ? string.Join(", ", values) : null;
            string? Text(string name) => First(name) is { } text ? ResolveText(text, texts) : null;

            return new CyDataFirewallRule
            {
                Id = id,
                Name = Text("Name"),
                Description = Text("Desc"),
                Group = Text("EmbedCtxt"),
                Source = source,
                Enabled = string.Equals(First("Active"), "TRUE", StringComparison.OrdinalIgnoreCase),
                Direction = First("Dir"),
                Action = First("Action"),
                Profiles = All("Profile"),
                Protocol = GetProtocol(First("Protocol")),
                LocalPorts = All("LPort", "LPort2_10"),
                RemotePorts = All("RPort", "RPort2_10"),
                LocalAddresses = All("LA4", "LA6"),
                RemoteAddresses = All("RA4", "RA42", "RA6", "RA62"),
                Program = First("App"),
                Service = First("Svc"),
                Package = First("PFN") ?? First("AppPkgId"),
                User = First("LUOwn")
            };
        }

        // "@FirewallAPI.dll,-25000" or "@{package?ms-resource://...}"; the original text if it cannot be resolved
        private static string ResolveText(string text, Dictionary<string, string> texts)
        {
            if (!text.StartsWith('@'))
            {
                return text;
            }

            if (texts.TryGetValue(text, out var resolved))
            {
                return resolved;
            }

            resolved = text;

            // The file is opened, not on a network path
            if (!CyFileForensic.IsNetworkPath(Environment.ExpandEnvironmentVariables(text[1..])))
            {
                Span<char> buffer = new char[1024];

                if (PInvoke.SHLoadIndirectString(text, buffer).Succeeded && buffer.IndexOf('\0') is > 0 and var end)
                {
                    resolved = new string(buffer[..end]);
                }
            }

            texts[text] = resolved;

            return resolved;
        }

        private static string? GetProtocol(string? protocol) => protocol switch
        {
            "1" => "ICMPv4",
            "2" => "IGMP",
            "6" => "TCP",
            "17" => "UDP",
            "41" => "IPv6",
            "47" => "GRE",
            "58" => "ICMPv6",
            _ => protocol
        };

        private static T[]? ToArray<T>(List<T> items) => items.Count > 0 ? [.. items] : null;
    }
}
