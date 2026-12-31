using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.NetManagement;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the local user accounts, on a domain controller the accounts of the domain.
    /// </summary>
    internal class CyDataCollectorUserAccount : ICyDataCollector
    {
        private const string DataName = "user-account";

        public string Name => DataName;

        // usri3_acct_expires of accounts that never expire
        private const uint TimeqForever = uint.MaxValue;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataUserAccount>();

            try
            {
                resultCollection.AddRange(CollectUserAccounts().OrderBy(item => item.Name, StringComparer.InvariantCultureIgnoreCase));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataUserAccount>>
            {
                Name = DataName,
                Data = resultCollection
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: {timer.ToDuration()})");

            return container;
        }

        private static unsafe List<CyDataUserAccount> CollectUserAccounts()
        {
            var resultCollection = new List<CyDataUserAccount>();

            // A domain controller has no local accounts
            var isLocal = !CyDomainRole.IsDomainController(out var domainName);
            var domain = isLocal ? Environment.MachineName : domainName ?? Environment.MachineName;

            // One reference time for all accounts, in whole seconds like the password age
            var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

            uint resumeHandle = 0;
            uint status;

            do
            {
                status = PInvoke.NetUserEnum(null, 3, NET_USER_ENUM_FILTER_FLAGS.FILTER_NORMAL_ACCOUNT, out byte* buffer, PInvoke.MAX_PREFERRED_LENGTH, out uint entriesRead, out _, ref resumeHandle);

                try
                {
                    if (status != PInvoke.NERR_Success && status != (uint)WIN32_ERROR.ERROR_MORE_DATA)
                    {
                        throw new Win32Exception((int)status);
                    }

                    var userInfos = (USER_INFO_3*)buffer;

                    for (int i = 0; i < entriesRead; i++)
                    {
                        CyCancellation.ThrowIfRequested();

                        try
                        {
                            resultCollection.Add(CreateUserAccount(userInfos[i], domain, isLocal, now));
                        }
                        catch (Exception e) when (e is not OperationCanceledException)
                        {
                            CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
                        }
                    }
                }
                finally
                {
                    if (buffer != null)
                    {
                        PInvoke.NetApiBufferFree(buffer);
                    }
                }
            }
            while (status == (uint)WIN32_ERROR.ERROR_MORE_DATA);

            return resultCollection;
        }

        private static CyDataUserAccount CreateUserAccount(in USER_INFO_3 userInfo, string domain, bool isLocal, DateTimeOffset now)
        {
            var flags = userInfo.usri3_flags;
            var name = userInfo.usri3_name.ToString() ?? string.Empty;

            var resultData = new CyDataUserAccount()
            {
                AccountType = GetAccountType((uint)flags),
                Caption = $"{domain}\\{name}",
                Description = userInfo.usri3_comment.ToString() ?? string.Empty,
                Disabled = flags.HasFlag(USER_ACCOUNT_FLAGS.UF_ACCOUNTDISABLE),
                Domain = domain,
                LocalAccount = isLocal,
                Lockout = flags.HasFlag(USER_ACCOUNT_FLAGS.UF_LOCKOUT),
                Name = name,
                PasswordChangeable = !flags.HasFlag(USER_ACCOUNT_FLAGS.UF_PASSWD_CANT_CHANGE),
                PasswordExpires = !flags.HasFlag(USER_ACCOUNT_FLAGS.UF_DONT_EXPIRE_PASSWD),
                PasswordRequired = !flags.HasFlag(USER_ACCOUNT_FLAGS.UF_PASSWD_NOTREQD),
                Role = GetRole((uint)userInfo.usri3_priv),
                Groups = GetGroups(name, isLocal),
                SidType = GetSidType(1),
                SamAccountName = name,
                BadLogonCount = (int)userInfo.usri3_bad_pw_count,
                LastLogon = userInfo.usri3_last_logon == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(userInfo.usri3_last_logon).ToStringIso(),
                // The age is 0 if the password was never set (e.g. built-in accounts), not the time of the collection
                LastPasswordSet = userInfo.usri3_password_age == 0 ? null : now.AddSeconds(-userInfo.usri3_password_age).ToStringIso(),
                AccountExpirationDate = userInfo.usri3_acct_expires == TimeqForever ? null : DateTimeOffset.FromUnixTimeSeconds(userInfo.usri3_acct_expires).ToStringIso()
            };

            try
            {
                resultData.Sid = new NTAccount(domain, name).Translate(typeof(SecurityIdentifier)).Value;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading security identifier of user account \"{resultData.Caption}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return resultData;
        }

        public static string[]? GetAccountType(uint accountType)
        {
            var resultCollection = new List<string>();

            if ((accountType & 256) != 0)
            {
                resultCollection.Add("TempDuplicateAccount");
            }

            if ((accountType & 512) != 0)
            {
                resultCollection.Add("NormalAccount");
            }

            if ((accountType & 2048) != 0)
            {
                resultCollection.Add("InterdomainTrustAccount");
            }

            if ((accountType & 4096) != 0)
            {
                resultCollection.Add("WorkstationTrustAccount");
            }

            if ((accountType & 8192) != 0)
            {
                resultCollection.Add("ServerTrustAccount");
            }

            return resultCollection.Count > 0? [.. resultCollection] : null;
        }

        public static string? GetSidType(byte sidType)
        {
            return sidType switch
            {
                1 => "User",
                2 => "Group",
                3 => "Domain",
                4 => "Alias",
                5 => "WellKnownGroup",
                6 => "DeletedAccount",
                7 => "Invalid",
                8 => "Unknown",
                9 => "Computer",
                _ => null
            };
        }

        // Names in the language of the system
        private static string[]? GetGroups(string name, bool isLocal)
        {
            // Local accounts are only in the global group "None"
            var result = isLocal ? GetLocalGroups(name) : [.. GetLocalGroups(name), .. GetGlobalGroups(name)];

            Array.Sort(result, StringComparer.OrdinalIgnoreCase);

            return result.Length > 0 ? result : null;
        }

        // Also through nested groups
        private static unsafe string[] GetLocalGroups(string name)
        {
            byte* buffer = null;

            try
            {
                var status = PInvoke.NetUserGetLocalGroups(null, name, 0, PInvoke.LG_INCLUDE_INDIRECT, out buffer, PInvoke.MAX_PREFERRED_LENGTH, out uint entriesRead, out _);

                if (status != PInvoke.NERR_Success)
                {
                    CyLog.Debug($"Reading local groups of user account \"{name}\" failed (reason: \"{new Win32Exception((int)status).ToMessage()}\")");
                    return [];
                }

                var groups = (LOCALGROUP_USERS_INFO_0*)buffer;
                var result = new string[entriesRead];

                for (int i = 0; i < entriesRead; i++)
                {
                    result[i] = groups[i].lgrui0_name.ToString();
                }

                return result;
            }
            finally
            {
                if (buffer != null)
                {
                    PInvoke.NetApiBufferFree(buffer);
                }
            }
        }

        // Only direct memberships, also in universal groups
        private static unsafe string[] GetGlobalGroups(string name)
        {
            byte* buffer = null;

            try
            {
                var status = PInvoke.NetUserGetGroups(null, name, 0, out buffer, PInvoke.MAX_PREFERRED_LENGTH, out uint entriesRead, out _);

                if (status != PInvoke.NERR_Success)
                {
                    CyLog.Debug($"Reading global groups of user account \"{name}\" failed (reason: \"{new Win32Exception((int)status).ToMessage()}\")");
                    return [];
                }

                var groups = (GROUP_USERS_INFO_0*)buffer;
                var result = new string[entriesRead];

                for (int i = 0; i < entriesRead; i++)
                {
                    result[i] = groups[i].grui0_name.ToString();
                }

                return result;
            }
            finally
            {
                if (buffer != null)
                {
                    PInvoke.NetApiBufferFree(buffer);
                }
            }
        }

        // usri3_priv, derived by Windows from the membership in Administrators, Users and Guests
        private static string? GetRole(uint privilege)
        {
            return privilege switch
            {
                0 => "Guest",
                1 => "User",
                2 => "Administrator",
                _ => null
            };
        }
    }
}
