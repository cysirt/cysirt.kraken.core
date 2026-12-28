using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Security;
using Windows.Win32.System.Diagnostics.ToolHelp;
using Windows.Win32.System.Threading;

namespace cysirt.kraken.core
{
    public static class CyExtensionProcess
    {
        /// <summary>
        /// Gets the parent process id from a snapshot, without access rights to the process.
        /// </summary>
        public static unsafe int? GetParentId(this Process process)
        {
            using var snapshot = new SafeFileHandle(PInvoke.CreateToolhelp32Snapshot(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0), ownsHandle: true);

            if (snapshot.IsInvalid)
            {
                return null;
            }

            var entry = new PROCESSENTRY32W { dwSize = (uint)sizeof(PROCESSENTRY32W) };

            if (!PInvoke.Process32FirstW(snapshot, ref entry))
            {
                return null;
            }

            do
            {
                if (entry.th32ProcessID == (uint)process.Id)
                {
                    return (int)entry.th32ParentProcessID;
                }
            }
            while (PInvoke.Process32NextW(snapshot, ref entry));

            return null;
        }

        /// <summary>
        /// Gets the user of the access token; requires the debug privilege for other users and protected processes.
        /// </summary>
        public static unsafe ICyDataProcessAccount? GetAccount(this Process process)
        {
            using var processHandle = new SafeFileHandle(PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)process.Id), ownsHandle: true);

            if (processHandle.IsInvalid || !PInvoke.OpenProcessToken(processHandle, TOKEN_ACCESS_MASK.TOKEN_QUERY, out SafeFileHandle tokenHandle))
            {
                return null;
            }

            using (tokenHandle)
            {
                PInvoke.GetTokenInformation(tokenHandle, TOKEN_INFORMATION_CLASS.TokenUser, Span<byte>.Empty, out uint length);

                if (length == 0)
                {
                    return null;
                }

                var buffer = new byte[length];

                if (!PInvoke.GetTokenInformation(tokenHandle, TOKEN_INFORMATION_CLASS.TokenUser, buffer, out _))
                {
                    return null;
                }

                SecurityIdentifier sid;

                fixed (byte* bufferPtr = buffer)
                {
                    sid = new SecurityIdentifier((IntPtr)((TOKEN_USER*)bufferPtr)->User.Sid);
                }

                string account;

                try
                {
                    account = sid.Translate(typeof(NTAccount)).Value;
                }
                catch (IdentityNotMappedException)
                {
                    // E.g. deleted account, domain account of an unreachable domain
                    return new CyDataProcessAccount
                    {
                        User = sid.Value,
                        Domain = string.Empty
                    };
                }

                // Same split as Win32_Process.GetOwner
                var separator = account.IndexOf('\\');

                return new CyDataProcessAccount
                {
                    User = separator >= 0 ? account[(separator + 1)..] : account,
                    Domain = separator >= 0 ? account[..separator] : string.Empty
                };
            }
        }
    }
}
