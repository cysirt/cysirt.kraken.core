using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Security.Principal;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Authentication.Identity;
using Windows.Win32.System.RemoteDesktop;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the logon sessions of the LSA with the terminal sessions of their users.
    /// </summary>
    internal class CyDataCollectorLogonSession : ICyDataCollector
    {
        private const string DataName = "logon-session";

        private const int AddressFamilyInet = 2;
        private const int AddressFamilyInet6 = 23;

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<CyDataLogonSession>();

            try
            {
                resultCollection.AddRange(CollectLogonSessions());
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            try
            {
                AddTerminalSessions(resultCollection);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of the terminal sessions failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataLogonSession>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? [.. resultCollection] : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (sessions: {resultCollection.Count}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        /// <summary>
        /// Formats a logon id like the event log, e.g. "0x3e7".
        /// </summary>
        public static string FormatLogonId(int highPart, uint lowPart) => $"0x{((long)highPart << 32) | lowPart:x}";

        private static unsafe List<CyDataLogonSession> CollectLogonSessions()
        {
            var resultCollection = new List<CyDataLogonSession>();
            var notAccessible = 0;

            Check(PInvoke.LsaEnumerateLogonSessions(out var count, out var ids));

            try
            {
                for (uint i = 0; i < count; i++)
                {
                    CyCancellation.ThrowIfRequested();

                    SECURITY_LOGON_SESSION_DATA* data;

                    // Also fails for sessions that ended meanwhile
                    if (PInvoke.LsaGetLogonSessionData(&ids[i], &data).SeverityCode != NTSTATUS.Severity.Success || data == null)
                    {
                        notAccessible++;
                        continue;
                    }

                    try
                    {
                        resultCollection.Add(new CyDataLogonSession
                        {
                            LogonId = FormatLogonId(ids[i].HighPart, ids[i].LowPart),
                            User = ToText(data->UserName),
                            Domain = ToText(data->LogonDomain),
                            Sid = data->Sid.Value != null ? new SecurityIdentifier((IntPtr)data->Sid.Value).Value : null,
                            LogonType = GetLogonType(data->LogonType),
                            AuthenticationPackage = ToText(data->AuthenticationPackage),
                            LogonTime = ToTime(data->LogonTime),
                            LogonServer = ToText(data->LogonServer),
                            DnsDomain = ToText(data->DnsDomainName),
                            UserPrincipalName = ToText(data->Upn),
                            SessionId = (int)data->Session
                        });
                    }
                    finally
                    {
                        PInvoke.LsaFreeReturnBuffer(data);
                    }
                }
            }
            finally
            {
                PInvoke.LsaFreeReturnBuffer(ids);
            }

            if (notAccessible > 0 && !CyPrivileges.IsAdministrator())
            {
                CyLog.Warning($"{notAccessible} of {count} logon sessions not accessible, administrative privileges required");
            }

            return resultCollection;
        }

        // To the logon sessions of the same user in the session (two with UAC), otherwise as own entry
        private static unsafe void AddTerminalSessions(List<CyDataLogonSession> logonSessions)
        {
            if (!PInvoke.WTSEnumerateSessions(HANDLE.Null, 0, 1, out var sessions, out var count))
            {
                throw new Win32Exception();
            }

            try
            {
                for (uint i = 0; i < count; i++)
                {
                    var sessionId = sessions[i].SessionId;

                    if (ReadTerminalSession(sessionId) is not var (user, domain, logonTime, terminalSession))
                    {
                        continue;
                    }

                    var matches = logonSessions.Where(item => item.SessionId == (int)sessionId && item.LogonId != null &&
                                                              string.Equals(item.User, user, StringComparison.OrdinalIgnoreCase)).ToList();

                    foreach (var match in matches)
                    {
                        match.TerminalSession = terminalSession;
                    }

                    if (matches.Count == 0)
                    {
                        logonSessions.Add(new CyDataLogonSession
                        {
                            User = user,
                            Domain = domain,
                            LogonTime = logonTime,
                            SessionId = (int)sessionId,
                            TerminalSession = terminalSession
                        });
                    }
                }
            }
            finally
            {
                PInvoke.WTSFreeMemory(sessions);
            }
        }

        /// <returns>Null for sessions without user, e.g. the services session and listeners.</returns>
        private static unsafe (string User, string? Domain, string? LogonTime, CyDataTerminalSession Session)? ReadTerminalSession(uint sessionId)
        {
            (string User, string? Domain, string? LogonTime, CyDataTerminalSession Session)? result = null;

            Query(sessionId, WTS_INFO_CLASS.WTSSessionInfo, (buffer, _) =>
            {
                var info = (WTSINFOW*)buffer;
                var user = NullIfEmpty(info->UserName.ToString());

                if (user == null)
                {
                    return;
                }

                result = (user, NullIfEmpty(info->Domain.ToString()), ToTime(info->LogonTime), new CyDataTerminalSession
                {
                    Name = NullIfEmpty(info->WinStationName.ToString()),
                    State = GetState(info->State),
                    ConnectTime = ToTime(info->ConnectTime),
                    DisconnectTime = ToTime(info->DisconnectTime),
                    LastInputTime = ToTime(info->LastInputTime)
                });
            });

            if (result is not { } session)
            {
                return null;
            }

            Query(sessionId, WTS_INFO_CLASS.WTSClientProtocolType, (buffer, _) => session.Session.Protocol = *(ushort*)buffer switch
            {
                0 => "Console",
                1 => "Citrix",
                2 => "RDP",
                var protocol => protocol.ToString(System.Globalization.CultureInfo.InvariantCulture)
            });

            Query(sessionId, WTS_INFO_CLASS.WTSClientName, (buffer, _) => session.Session.ClientName = NullIfEmpty(new string((char*)buffer)));

            // The address starts at the third byte
            Query(sessionId, WTS_INFO_CLASS.WTSClientAddress, (buffer, _) =>
            {
                var address = (byte*)buffer + sizeof(uint) + 2;

                session.Session.ClientAddress = *(uint*)buffer switch
                {
                    AddressFamilyInet => new IPAddress(new ReadOnlySpan<byte>(address, 4)).ToString(),
                    AddressFamilyInet6 => new IPAddress(new ReadOnlySpan<byte>(address, 16)).ToString(),
                    _ => null
                };
            });

            return session;
        }

        private static unsafe void Query(uint sessionId, WTS_INFO_CLASS informationClass, Action<IntPtr, uint> read)
        {
            if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, sessionId, informationClass, out var buffer, out var length))
            {
                CyLog.Debug($"Reading {informationClass} of session {sessionId} failed (reason: \"{new Win32Exception().ToMessage()}\")");
                return;
            }

            try
            {
                if (buffer.Value != null && length > 0)
                {
                    read((IntPtr)buffer.Value, length);
                }
            }
            finally
            {
                PInvoke.WTSFreeMemory(buffer.Value);
            }
        }

        private static void Check(NTSTATUS status)
        {
            if (status.SeverityCode != NTSTATUS.Severity.Success)
            {
                throw new Win32Exception((int)PInvoke.LsaNtStatusToWinError(status));
            }
        }

        private static unsafe string? ToText(LSA_UNICODE_STRING text) =>
            text.Length > 0 && text.Buffer.Value != null ? new string(text.Buffer.Value, 0, text.Length / sizeof(char)) : null;

        private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

        // 0 and the maximum value: not set
        private static string? ToTime(long fileTime) =>
            fileTime > 0 && fileTime < DateTime.MaxValue.ToFileTimeUtc() ? DateTimeOffset.FromFileTime(fileTime).ToStringIso() : null;

        private static string GetState(WTS_CONNECTSTATE_CLASS state) => state.ToString() is var name && name.StartsWith("WTS", StringComparison.Ordinal) ? name[3..] : name;

        private static string GetLogonType(uint logonType) => logonType switch
        {
            0 => "System",
            2 => "Interactive",
            3 => "Network",
            4 => "Batch",
            5 => "Service",
            6 => "Proxy",
            7 => "Unlock",
            8 => "NetworkCleartext",
            9 => "NewCredentials",
            10 => "RemoteInteractive",
            11 => "CachedInteractive",
            12 => "CachedRemoteInteractive",
            13 => "CachedUnlock",
            _ => logonType.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
    }
}
