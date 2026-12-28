using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Reverse DNS lookups, only on request: they cause network traffic.
    /// </summary>
    internal static partial class CyExtensionDns
    {
        // NI_MAXHOST
        private const int MaximumHostNameLength = 1025;

        // NI_NAMEREQD: fail instead of returning the address as text
        private const int NameRequired = 0x04;

        // Once per run, connections often share addresses
        private static readonly ConcurrentDictionary<string, string?> HostNames = new(StringComparer.OrdinalIgnoreCase);

        // Stays started for the process, like in the .NET runtime
        private static readonly Lazy<bool> Winsock = new(StartWinsock);

        /// <returns>Null for unspecified, loopback and broadcast addresses or if the lookup fails.</returns>
        public static string? GetHostName(string? ipAddress)
        {
            if (string.IsNullOrEmpty(ipAddress))
            {
                return null;
            }

            // A lookup can wait seconds for the name server
            CyCancellation.ThrowIfRequested();

            return HostNames.GetOrAdd(ipAddress, static address =>
            {
                try
                {
                    var ipa = IPAddress.Parse(address);

                    return (ipa.Equals(IPAddress.Any) || ipa.Equals(IPAddress.IPv6Any) || IPAddress.IsLoopback(ipa) || ipa.Equals(IPAddress.Broadcast)) ? null : GetNameInfo(ipa);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Addresses without reverse DNS entry are common
                    CyLog.Debug($"Resolution of host entry for IP address \"{address}\" failed (reason: \"{e.ToMessage()}\")");
                }

                return null;
            });
        }

        // Not Dns.GetHostEntry: it also looks up the returned name, a query that reaches the name server of a possibly
        // attacker's domain
        private static unsafe string GetNameInfo(IPAddress address)
        {
            if (!Winsock.Value)
            {
                throw new SocketException((int)SocketError.NotInitialized);
            }

            var socketAddress = new IPEndPoint(address, 0).Serialize();
            var socketAddressBytes = socketAddress.Buffer.Span[..socketAddress.Size];

            char* hostName = stackalloc char[MaximumHostNameLength];

            fixed (byte* socketAddressPtr = socketAddressBytes)
            {
                if (GetNameInfoW(socketAddressPtr, socketAddressBytes.Length, hostName, MaximumHostNameLength, null, 0, NameRequired) != 0)
                {
                    throw new SocketException(Marshal.GetLastPInvokeError());
                }
            }

            return new string(hostName);
        }

        private static unsafe bool StartWinsock()
        {
            // WSADATA, not evaluated (its layout differs between 32 and 64 bit)
            byte* data = stackalloc byte[1024];

            return WSAStartup(0x0202, data) == 0;
        }

        [LibraryImport("ws2_32.dll", EntryPoint = "WSAStartup")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static unsafe partial int WSAStartup(ushort versionRequested, byte* data);

        [LibraryImport("ws2_32.dll", EntryPoint = "GetNameInfoW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static unsafe partial int GetNameInfoW(byte* socketAddress, int socketAddressLength, char* hostName, uint hostNameLength, char* serviceName, uint serviceNameLength, int flags);
    }
}
