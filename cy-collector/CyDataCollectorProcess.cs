using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.ToolHelp;
using Windows.Win32.System.Threading;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the running processes with their modules.
    /// </summary>
    internal class CyDataCollectorProcess : ICyDataCollector
    {
        private const string DataName = "process";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataProcess>();

            foreach (var item in Process.GetProcesses())
            {
                CyCancellation.ThrowIfRequested();

                using (item)
                {
                    resultCollection.Add(Collect(item, coreConfiguration));
                }
            }

            // Access errors of protected processes are expected, debug entries only
            var incomplete = resultCollection.Count(item => item.Module == null);

            if (incomplete > 0 && coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Process))
            {
                CyLog.Information($"Executable of {incomplete} of {resultCollection.Count} processes not collected (system processes without executable, not accessible)");
            }

            var container = new CyDataContainer<List<ICyDataProcess>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (processes: {resultCollection.Count}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        /// <summary>
        /// Collects a reference to a process, e.g. the owner of a connection.
        /// </summary>
        public static ICyDataProcessReference CollectReference(uint processId)
        {
            var resultData = new CyDataProcessReference
            {
                Id = (int)processId,
                FileName = GetImageFileName(processId)
            };

            try
            {
                using var process = Process.GetProcessById((int)processId);

                resultData.Name = process.ProcessName;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // May have ended since the connection or service was read
                CyLog.Debug($"Reading name of process id {processId} failed (reason: \"{e.ToMessage()}\")");

                resultData.Name = resultData.FileName != null ? Path.GetFileNameWithoutExtension(resultData.FileName) : null;
            }

            return resultData;
        }

        /// <summary>
        /// Collects a process, incomplete if parts are not accessible.
        /// </summary>
        public static ICyDataProcess Collect(Process process, ICyCoreConfiguration coreConfiguration)
        {
            var resultData = new CyDataProcess
            {
                Id = process.Id,
                Name = process.ProcessName,
                FileName = GetImageFileName((uint)process.Id),
                CommandLine = process.GetCommandLine(),
                SessionId = process.SessionId
            };

            int? parentId = process.GetParentId();

            if (parentId != null)
            {
                resultData.ParentId = Convert.ToInt32(parentId);
            }

            try
            {
                try
                {
                    resultData.StartTime = process.StartTime == DateTime.MinValue ? null : process.StartTime.ToUniversalTime().ToStringIso();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogAccessFailure($"Reading start time of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
                }

                resultData.MainWindowTitle = string.IsNullOrEmpty(process.MainWindowTitle) ? null : process.MainWindowTitle;

                // A failed token must not prevent the module collection
                try
                {
                    if (process.GetToken() is { } token)
                    {
                        resultData.Account = token.Account;
                        resultData.IntegrityLevel = token.IntegrityLevel;
                        resultData.LogonId = token.LogonId;
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogAccessFailure($"Reading token of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
                }

                var fileObjects = coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Process);

                if (fileObjects)
                {
                    CollectMainModule(process, resultData, coreConfiguration);
                }

                CollectModules(process, resultData, fileObjects, coreConfiguration);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data for process \"{resultData.Name}\" failed (id: {resultData.Id}, session id: {resultData.SessionId}, reason: \"{e.ToMessage()}\")");
            }

            return resultData;
        }

        private static void CollectMainModule(Process process, CyDataProcess resultData, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                var mainModule = process.MainModule;

                if (mainModule?.FileName != null)
                {
                    resultData.Module = CyDataCollectorModule.Collect(mainModule.FileName, coreConfiguration);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogAccessFailure($"Reading main module of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
            }

            // The executable of a protected process is often readable on disk
            if (resultData.Module == null && resultData.FileName != null)
            {
                resultData.Module = CyDataCollectorModule.Collect(resultData.FileName, coreConfiguration);
            }

        }

        private static void CollectModules(Process process, CyDataProcess resultData, bool fileObjects, ICyCoreConfiguration coreConfiguration)
        {
            var modules = new List<ICyDataModule>();

            try
            {
                var paths = GetModulePaths((uint)process.Id);

                foreach (var path in fileObjects ? paths : [])
                {
                    if (CyDataCollectorModule.Collect(path, coreConfiguration) is { } dataModule)
                    {
                        modules.Add(dataModule);
                    }
                }

                resultData.ModulePaths = paths.Count > 0 ? [.. paths] : null;
                resultData.Modules = modules.Count > 0 ? [.. modules] : null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogAccessFailure($"Reading modules of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
            }
        }

        // Reads the module list once; Process.Modules walks it again for every module, seconds for large processes
        private static List<string> GetModulePaths(uint processId)
        {
            const string longPathPrefix = @"\\?\";

            using var snapshot = CreateModuleSnapshot(processId);

            var paths = new List<string>();
            var entry = new MODULEENTRY32W { dwSize = (uint)Marshal.SizeOf<MODULEENTRY32W>() };

            for (bool found = PInvoke.Module32FirstW(snapshot, ref entry); found; found = PInvoke.Module32NextW(snapshot, ref entry))
            {
                CyCancellation.ThrowIfRequested();

                var path = entry.szExePath.ToString();

                if (path.Length > 0)
                {
                    paths.Add(path.StartsWith(longPathPrefix, StringComparison.Ordinal) ? path[longPathPrefix.Length..] : path);
                }
            }

            return paths;
        }

        private static SafeFileHandle CreateModuleSnapshot(uint processId)
        {
            const CREATE_TOOLHELP_SNAPSHOT_FLAGS flags = CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPMODULE | CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPMODULE32;

            // The modules of 64-bit processes are never readable for a 32-bit process
            var sameBitness = Environment.Is64BitProcess == Environment.Is64BitOperatingSystem;

            for (int attempt = 1; ; attempt++)
            {
                var snapshot = new SafeFileHandle(PInvoke.CreateToolhelp32Snapshot(flags, processId), ownsHandle: true);

                if (!snapshot.IsInvalid)
                {
                    return snapshot;
                }

                var error = Marshal.GetLastPInvokeError();

                snapshot.Dispose();

                // The module list is just changing, e.g. while the process starts
                if (attempt == 10 || !(error == (int)WIN32_ERROR.ERROR_BAD_LENGTH || error == (int)WIN32_ERROR.ERROR_PARTIAL_COPY && sameBitness))
                {
                    throw new Win32Exception(error);
                }

                Thread.Sleep(1);
            }
        }

        // Access errors are expected and summarized, other errors are warnings
        private static void LogAccessFailure(string message, Exception e)
        {
            if (e is Win32Exception)
            {
                CyLog.Debug(message);
            }
            else
            {
                CyLog.Warning(message);
            }
        }

        // Limited query access only: works for many processes whose modules cannot be read
        private static string? GetImageFileName(uint processId)
        {
            try
            {
                using var process = new SafeFileHandle(PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId), ownsHandle: true);

                if (process.IsInvalid)
                {
                    return null;
                }

                Span<char> buffer = stackalloc char[1024];
                uint length = (uint)buffer.Length;

                if (!PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length))
                {
                    return null;
                }

                // Minimal processes (e.g. "Registry") report their name only
                var fileName = new string(buffer[..(int)length]);

                return Path.IsPathFullyQualified(fileName) ? fileName : null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading executable of process id {processId} failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }
    }
}
