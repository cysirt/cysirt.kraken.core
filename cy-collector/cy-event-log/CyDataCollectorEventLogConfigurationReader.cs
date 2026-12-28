using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Authentication.Identity;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Reads the logging configuration: audit policy, command line auditing, PowerShell logging, Sysmon.
    /// </summary>
    internal static class CyDataCollectorEventLogConfigurationReader
    {
        public static ICyDataEventLogConfiguration Read()
        {
            return new CyDataEventLogConfiguration
            {
                AuditPolicy = ReadAuditPolicy(),
                Settings = ReadSettings()
            };
        }

        // Like "auditpol /get /category:*"; requires the security privilege, enabled by CyCore
        private static unsafe ICyDataAuditPolicySetting[]? ReadAuditPolicy()
        {
            if (!CyPrivileges.IsAdministrator())
            {
                CyLog.Information("Audit policy not collected, administrative permissions required");

                return null;
            }

            var result = new List<ICyDataAuditPolicySetting>();

            Guid* categories = null;

            try
            {
                if (!PInvoke.AuditEnumerateCategories(out categories, out uint categoryCount))
                {
                    CyLog.Warning($"Enumerating audit policy categories failed (reason: \"{new Win32Exception(Marshal.GetLastWin32Error()).ToMessage()}\")");

                    return null;
                }

                for (int i = 0; i < categoryCount; i++)
                {
                    var categoryName = LookupName(categories[i], isCategory: true);

                    Guid* subcategories = null;
                    AUDIT_POLICY_INFORMATION* policies = null;

                    try
                    {
                        if (!PInvoke.AuditEnumerateSubCategories(categories[i], false, out subcategories, out uint subcategoryCount) || subcategoryCount == 0)
                        {
                            continue;
                        }

                        if (!PInvoke.AuditQuerySystemPolicy(new ReadOnlySpan<Guid>(subcategories, (int)subcategoryCount), out policies))
                        {
                            CyLog.Warning($"Querying audit policy of category \"{categoryName}\" failed (reason: \"{new Win32Exception(Marshal.GetLastWin32Error()).ToMessage()}\")");

                            continue;
                        }

                        for (int j = 0; j < subcategoryCount; j++)
                        {
                            var policy = policies[j];

                            result.Add(new CyDataAuditPolicySetting
                            {
                                Category = categoryName,
                                Subcategory = LookupName(policy.AuditSubCategoryGuid, isCategory: false),
                                SubcategoryGuid = policy.AuditSubCategoryGuid.ToString("D"),
                                Success = (policy.AuditingInformation & PInvoke.POLICY_AUDIT_EVENT_SUCCESS) != 0,
                                Failure = (policy.AuditingInformation & PInvoke.POLICY_AUDIT_EVENT_FAILURE) != 0
                            });
                        }
                    }
                    finally
                    {
                        if (policies != null)
                        {
                            PInvoke.AuditFree(policies);
                        }

                        if (subcategories != null)
                        {
                            PInvoke.AuditFree(subcategories);
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the audit policy failed (reason: \"{e.ToMessage()}\")");
            }
            finally
            {
                if (categories != null)
                {
                    PInvoke.AuditFree(categories);
                }
            }

            return result.Count > 0 ? [.. result] : null;
        }

        private static unsafe string? LookupName(Guid guid, bool isCategory)
        {
            PWSTR name = default;

            try
            {
                var found = isCategory ? PInvoke.AuditLookupCategoryName(guid, out name) : PInvoke.AuditLookupSubCategoryName(guid, out name);

                return found ? name.ToString() : guid.ToString("D");
            }
            finally
            {
                if (name.Value != null)
                {
                    PInvoke.AuditFree(name.Value);
                }
            }
        }

        // Only configured settings
        private static Dictionary<string, string?>? ReadSettings()
        {
            var settings = new Dictionary<string, string?>(StringComparer.Ordinal);

            try
            {
                using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);

                void Read(string keyPath, string valueName, string settingName)
                {
                    using var key = machine.OpenSubKey(keyPath, false);

                    if (key?.GetValue(valueName) is { } value)
                    {
                        settings[settingName] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                    }
                }

                // Command line in process creation events (Security 4688)
                Read(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\Audit", "ProcessCreationIncludeCmdLine_Enabled", "ProcessCreationIncludeCmdLine");

                // Advanced audit policy (subcategories) overrides the legacy audit policy
                Read(@"SYSTEM\CurrentControlSet\Control\Lsa", "SCENoApplyLegacyAuditPolicy", "AuditPolicySubcategoryOverride");

                foreach (var (prefix, policyKey) in new[] { ("PowerShell", @"SOFTWARE\Policies\Microsoft\Windows\PowerShell"), ("PowerShellCore", @"SOFTWARE\Policies\Microsoft\PowerShellCore") })
                {
                    Read($@"{policyKey}\ScriptBlockLogging", "EnableScriptBlockLogging", $"{prefix}.ScriptBlockLogging");
                    Read($@"{policyKey}\ScriptBlockLogging", "EnableScriptBlockInvocationLogging", $"{prefix}.ScriptBlockInvocationLogging");
                    Read($@"{policyKey}\ModuleLogging", "EnableModuleLogging", $"{prefix}.ModuleLogging");
                    Read($@"{policyKey}\Transcription", "EnableTranscripting", $"{prefix}.Transcription");
                    Read($@"{policyKey}\Transcription", "OutputDirectory", $"{prefix}.TranscriptionDirectory");
                }

                ReadSysmon(machine, settings);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading the logging settings failed (reason: \"{e.ToMessage()}\")");
            }

            return settings.Count > 0 ? settings : null;
        }

        // By image path: the names can be changed at installation
        private static void ReadSysmon(RegistryKey machine, Dictionary<string, string?> settings)
        {
            using var servicesKey = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services", false);

            foreach (var serviceName in servicesKey?.GetSubKeyNames() ?? [])
            {
                try
                {
                    using var serviceKey = servicesKey!.OpenSubKey(serviceName, false);

                    if (serviceKey?.GetValue("ImagePath") is not string imagePath || !Path.GetFileName(imagePath.Trim('"')).StartsWith("sysmon", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var isDriver = serviceKey.GetValue("Type") is int type && (type & 0x0F) != 0;

                    settings[isDriver ? "Sysmon.Driver" : "Sysmon.Service"] = serviceName;
                    settings[isDriver ? "Sysmon.DriverImagePath" : "Sysmon.ServiceImagePath"] = imagePath;
                }
                catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException)
                {
                    // Cannot be Sysmon's
                }
            }
        }
    }
}
