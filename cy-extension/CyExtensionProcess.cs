using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Security;
using Windows.Win32.System.Diagnostics.ToolHelp;
using Windows.Win32.System.Threading;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <param name="LogonId">E.g. "0x3e7".</param>
    internal sealed record CyProcessToken(CyDataProcessAccount? Account, string? IntegrityLevel, string? LogonId);

    internal static partial class CyExtensionProcess
    {
        // Windows 8.1 and later, only needs limited query access
        private const int ProcessCommandLineInformation = 60;

        private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
        private const int StatusBufferTooSmall = unchecked((int)0xC0000023);
        private const int StatusBufferOverflow = unchecked((int)0x80000005);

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
        /// Gets the command line the process was started with; the process can have changed it since.
        /// </summary>
        /// <returns>Null if the process cannot be opened or has no command line.</returns>
        public static unsafe string? GetCommandLine(this Process process)
        {
            using var processHandle = Open(process);

            if (processHandle.IsInvalid)
            {
                return null;
            }

            uint length = 1024;

            for (int attempt = 0; attempt < 4; attempt++)
            {
                var buffer = new byte[length];

                fixed (byte* bufferPtr = buffer)
                {
                    var status = NtQueryInformationProcess(processHandle, ProcessCommandLineInformation, bufferPtr, length, out var requiredLength);

                    if (status is StatusInfoLengthMismatch or StatusBufferTooSmall or StatusBufferOverflow && requiredLength > length)
                    {
                        length = requiredLength;
                        continue;
                    }

                    if (status < 0)
                    {
                        CyLog.Debug($"Reading command line of process id {process.Id} failed (status: 0x{status:X8})");
                        return null;
                    }

                    // UNICODE_STRING with a pointer into the buffer, length in bytes
                    var text = (UnicodeString*)bufferPtr;

                    return text->Length > 0 && text->Buffer != null ? new string(text->Buffer, 0, text->Length / sizeof(char)) : null;
                }
            }

            return null;
        }

        /// <summary>
        /// Gets the data of the access token; requires the debug privilege for other users and protected processes.
        /// </summary>
        /// <returns>Null if the token cannot be opened.</returns>
        public static unsafe CyProcessToken? GetToken(this Process process)
        {
            using var processHandle = Open(process);

            if (processHandle.IsInvalid || !PInvoke.OpenProcessToken(processHandle, TOKEN_ACCESS_MASK.TOKEN_QUERY, out SafeFileHandle tokenHandle))
            {
                return null;
            }

            using (tokenHandle)
            {
                CyDataProcessAccount? account = null;
                string? integrityLevel = null;
                string? logonId = null;

                fixed (byte* user = ReadTokenInformation(tokenHandle, TOKEN_INFORMATION_CLASS.TokenUser))
                {
                    if (user != null)
                    {
                        account = GetAccount(new SecurityIdentifier((IntPtr)((TOKEN_USER*)user)->User.Sid));
                    }
                }

                fixed (byte* label = ReadTokenInformation(tokenHandle, TOKEN_INFORMATION_CLASS.TokenIntegrityLevel))
                {
                    if (label != null)
                    {
                        integrityLevel = GetIntegrityLevel(new SecurityIdentifier((IntPtr)((TOKEN_MANDATORY_LABEL*)label)->Label.Sid));
                    }
                }

                fixed (byte* statistics = ReadTokenInformation(tokenHandle, TOKEN_INFORMATION_CLASS.TokenStatistics))
                {
                    if (statistics != null)
                    {
                        var id = ((TOKEN_STATISTICS*)statistics)->AuthenticationId;

                        logonId = CyDataCollectorLogonSession.FormatLogonId(id.HighPart, id.LowPart);
                    }
                }

                return new CyProcessToken(account, integrityLevel, logonId);
            }
        }

        private static SafeFileHandle Open(Process process) =>
            new(PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)process.Id), ownsHandle: true);

        private static byte[]? ReadTokenInformation(SafeFileHandle tokenHandle, TOKEN_INFORMATION_CLASS informationClass)
        {
            PInvoke.GetTokenInformation(tokenHandle, informationClass, Span<byte>.Empty, out uint length);

            if (length == 0)
            {
                return null;
            }

            var buffer = new byte[length];

            return PInvoke.GetTokenInformation(tokenHandle, informationClass, buffer, out _) ? buffer : null;
        }

        private static CyDataProcessAccount GetAccount(SecurityIdentifier sid)
        {
            string account;

            try
            {
                account = sid.Translate(typeof(NTAccount)).Value;
            }
            catch (Exception e) when (e is SystemException and not OperationCanceledException)
            {
                // E.g. deleted account, domain account of an unreachable domain
                return new CyDataProcessAccount
                {
                    User = sid.Value,
                    Domain = string.Empty,
                    Sid = sid.Value
                };
            }

            // Same split as Win32_Process.GetOwner
            var separator = account.IndexOf('\\');

            return new CyDataProcessAccount
            {
                User = separator >= 0 ? account[(separator + 1)..] : account,
                Domain = separator >= 0 ? account[..separator] : string.Empty,
                Sid = sid.Value
            };
        }

        // S-1-16-<level>
        private static string GetIntegrityLevel(SecurityIdentifier sid) => sid.Value[(sid.Value.LastIndexOf('-') + 1)..] switch
        {
            "0" => "Untrusted",
            "4096" => "Low",
            "8192" => "Medium",
            "8448" => "MediumPlus",
            "12288" => "High",
            "16384" => "System",
            "20480" => "Protected",
            "28672" => "Secure",
            var level => level
        };

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct UnicodeString
        {
            public ushort Length;
            public ushort MaximumLength;
            public char* Buffer;
        }

        [LibraryImport("ntdll.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static unsafe partial int NtQueryInformationProcess(SafeFileHandle process, int informationClass, byte* information, uint length, out uint returnLength);
    }
}
