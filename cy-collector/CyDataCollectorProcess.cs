using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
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

                // A failed account lookup (e.g. domain not reachable) must not prevent the module collection
                try
                {
                    resultData.Account = process.GetAccount();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogAccessFailure($"Reading account of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
                }

                if (coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Process))
                {
                    CollectModules(process, resultData, coreConfiguration);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data for process \"{resultData.Name}\" failed (id: {resultData.Id}, session id: {resultData.SessionId}, reason: \"{e.ToMessage()}\")");
            }

            return resultData;
        }

        private static void CollectModules(Process process, CyDataProcess resultData, ICyCoreConfiguration coreConfiguration)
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

            var modules = new List<ICyDataModule>();

            try
            {
                foreach (ProcessModule item in process.Modules)
                {
                    using (item)
                    {
                        if (item.FileName != null && CyDataCollectorModule.Collect(item.FileName, coreConfiguration) is { } dataModule)
                        {
                            modules.Add(dataModule);
                        }
                    }
                }

                if (modules.Count > 0)
                {
                    resultData.Modules = [.. modules];
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogAccessFailure($"Reading modules of process \"{resultData.Name}\" failed (reason: \"{e.ToMessage()}\")", e);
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
