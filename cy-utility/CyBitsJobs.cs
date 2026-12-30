using System.Runtime.InteropServices;

namespace cysirt.kraken.core
{
    /// <param name="CommandLine">Started when the job completes or fails, null for none.</param>
    /// <param name="Owner">SID.</param>
    internal sealed record CyBitsJob(string? Name, string? Owner, string? CommandLine, DateTimeOffset? Created);

    /// <summary>
    /// Reads the jobs of the Background Intelligent Transfer Service through its COM interfaces, called through their
    /// function tables: trimming switches off the COM support of .NET.
    /// </summary>
    internal static unsafe partial class CyBitsJobs
    {
        private const int MultiThreaded = 0x0;
        private const int ChangedMode = unchecked((int)0x80010106);
        private const int LocalServer = 0x4;

        // RPC_C_AUTHN_DEFAULT, RPC_C_AUTHZ_DEFAULT, RPC_C_AUTHN_LEVEL_PKT_PRIVACY, RPC_C_IMP_LEVEL_IMPERSONATE
        private const int AuthenticationDefault = -1;
        private const int AuthorizationDefault = -1;
        private const int AuthenticationLevelPrivacy = 6;
        private const int ImpersonationLevelImpersonate = 3;

        // Needs administrative privileges
        private const uint AllUsers = 1;

        private static readonly Guid BackgroundCopyManager = new("4991d34b-80a1-4291-83b6-3328366b9097");
        private static readonly Guid IBackgroundCopyManager = new("5ce34c0d-0dc9-4c1f-897c-daa1b78cee7c");
        private static readonly Guid IBackgroundCopyJob2 = new("54b50739-686f-45eb-9dff-d6a9a0faa9af");

        /// <remarks>
        /// Starts the service if it is not running: check it before.
        /// </remarks>
        /// <exception cref="COMException">The jobs cannot be read.</exception>
        public static List<CyBitsJob> Read(bool allUsers)
        {
            var initialized = CoInitializeEx(0, MultiThreaded);

            if (initialized != ChangedMode)
            {
                Marshal.ThrowExceptionForHR(initialized);
            }

            nint manager = 0;
            nint enumerator = 0;

            try
            {
                var clsid = BackgroundCopyManager;
                var iid = IBackgroundCopyManager;

                Marshal.ThrowExceptionForHR(CoCreateInstance(&clsid, 0, LocalServer, &iid, &manager));
                SetProxyBlanket(manager);

                // IBackgroundCopyManager::EnumJobs
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(manager, 5))(manager, allUsers ? AllUsers : 0, &enumerator));
                SetProxyBlanket(enumerator);

                var jobs = new List<CyBitsJob>();

                while (true)
                {
                    CyCancellation.ThrowIfRequested();

                    // IEnumBackgroundCopyJobs::Next
                    nint job = 0;
                    uint fetched = 0;

                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, uint, nint*, uint*, int>)Method(enumerator, 3))(enumerator, 1, &job, &fetched));

                    if (fetched == 0)
                    {
                        return jobs;
                    }

                    try
                    {
                        SetProxyBlanket(job);
                        jobs.Add(ReadJob(job));
                    }
                    finally
                    {
                        Release(job);
                    }
                }
            }
            finally
            {
                Release(enumerator);
                Release(manager);

                if (initialized >= 0)
                {
                    CoUninitialize();
                }
            }
        }

        private static CyBitsJob ReadJob(nint job)
        {
            // IBackgroundCopyJob::GetTimes: creation, modification, transfer completion
            var times = stackalloc long[3];
            var hasTimes = ((delegate* unmanaged[Stdcall]<nint, long*, int>)Method(job, 13))(job, times) >= 0 && times[0] > 0;

            // IBackgroundCopyJob::GetDisplayName, GetOwner
            return new CyBitsJob(ReadString(job, 18), ReadString(job, 16), ReadCommandLine(job), hasTimes ? DateTimeOffset.FromFileTime(times[0]) : null);
        }

        private static string? ReadCommandLine(nint job)
        {
            var iid = IBackgroundCopyJob2;
            nint job2 = 0;

            // IUnknown::QueryInterface
            if (((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(job, 0))(job, &iid, &job2) < 0)
            {
                return null;
            }

            try
            {
                SetProxyBlanket(job2);

                // IBackgroundCopyJob2::GetNotifyCmdLine
                nint program = 0;
                nint parameters = 0;

                if (((delegate* unmanaged[Stdcall]<nint, nint*, nint*, int>)Method(job2, 36))(job2, &program, &parameters) < 0)
                {
                    return null;
                }

                var programText = TakeString(program);
                var parametersText = TakeString(parameters);

                // The parameters usually repeat the program as first argument
                return programText == null ? null
                    : parametersText == null ? programText
                    : parametersText.TrimStart('"').StartsWith(programText, StringComparison.OrdinalIgnoreCase) ? parametersText
                    : $"\"{programText}\" {parametersText}";
            }
            finally
            {
                Release(job2);
            }
        }

        private static string? ReadString(nint job, int method)
        {
            nint text = 0;

            return ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(job, method))(job, &text) >= 0 ? TakeString(text) : null;
        }

        private static string? TakeString(nint text)
        {
            if (text == 0)
            {
                return null;
            }

            var result = Marshal.PtrToStringUni(text);

            Marshal.FreeCoTaskMem(text);

            return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        }

        private static void* Method(nint instance, int index) => (*(void***)instance)[index];

        private static void Release(nint instance)
        {
            if (instance != 0)
            {
                ((delegate* unmanaged[Stdcall]<nint, uint>)Method(instance, 2))(instance);
            }
        }

        // The service requires impersonation
        private static void SetProxyBlanket(nint proxy) =>
            Marshal.ThrowExceptionForHR(CoSetProxyBlanket(proxy, AuthenticationDefault, AuthorizationDefault, -1, AuthenticationLevelPrivacy, ImpersonationLevelImpersonate, 0, 0));

        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial int CoInitializeEx(nint reserved, int coInit);

        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial void CoUninitialize();

        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial int CoCreateInstance(Guid* clsid, nint outer, int context, Guid* iid, nint* instance);

        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial int CoSetProxyBlanket(nint proxy, int authentication, int authorization, nint principal, int authenticationLevel,
            int impersonationLevel, nint identity, int capabilities);
    }
}
