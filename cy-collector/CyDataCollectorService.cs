using System.Diagnostics;
using System.Security;
using System.ServiceProcess;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.System.Services;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the Windows services.
    /// </summary>
    internal class CyDataCollectorService : ICyDataCollector
    {
        private const string DataName = "service";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();
            var resultCollection = new List<ICyDataService>();

            try
            {
                ServiceController[] services = ServiceController.GetServices();

                foreach (var service in services)
                {
                    CyCancellation.ThrowIfRequested();

                    try
                    {
                        ICyDataService? dataService = Collect(service, coreConfiguration);
                        if (dataService != null)
                        {
                            resultCollection.Add(dataService);
                        }
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        CyLog.Warning($"Collection of {DataName} data for service \"{service.ServiceName}\" failed (reason: \"{e.ToMessage()}\")");
                    }
                    finally
                    {
                        service.Dispose();
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
                return null;
            }

            var container = new CyDataContainer<List<ICyDataService>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();
            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\", services: {resultCollection.Count})");

            return container;
        }

        private static CyDataService? Collect(ServiceController serviceController, ICyCoreConfiguration coreConfiguration)
        {
            if (serviceController == null)
                return null;

            try
            {
                var dataService = new CyDataService
                {
                    Name = serviceController.ServiceName,
                    DisplayName = serviceController.DisplayName,
                    Status = serviceController.Status.ToString(),
                    Started = serviceController.Status == ServiceControllerStatus.Running,
                    StartMode = serviceController.StartType.ToString(),
                    DependentServices = GetServiceNames(serviceController.ServiceName, () => serviceController.DependentServices),
                    Dependencies = GetServiceNames(serviceController.ServiceName, () => serviceController.ServicesDependedOn)
                };

                EnhanceServiceData(serviceController, dataService, coreConfiguration);

                CollectDll(dataService, coreConfiguration);

                if (dataService.ProcessId != 0)
                {
                    dataService.Process = CyDataCollectorProcess.CollectReference(dataService.ProcessId);
                }

                if (!string.IsNullOrWhiteSpace(dataService.StartCommand))
                {
                    CollectExecutableInfo(dataService, coreConfiguration);
                }

                return dataService;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data for service \"{serviceController.ServiceName}\" failed (reason: \"{e.ToMessage()}\")");
                return null;
            }
        }

        // Data that ServiceController does not provide
        private static void EnhanceServiceData(ServiceController serviceController, CyDataService dataService, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                using var scManager = PInvoke.OpenSCManager((string?)null, (string?)null,
                    PInvoke.SC_MANAGER_ENUMERATE_SERVICE | PInvoke.SC_MANAGER_CONNECT);

                if (scManager.IsInvalid)
                    return;

                using var serviceHandle = PInvoke.OpenService(scManager, serviceController.ServiceName, PInvoke.SERVICE_QUERY_CONFIG | PInvoke.SERVICE_QUERY_STATUS);

                if (serviceHandle.IsInvalid)
                    return;

                var serviceConfig = GetServiceConfiguration(serviceHandle);
                if (serviceConfig != null)
                {
                    dataService.StartCommand = serviceConfig.BinaryPathName;
                    dataService.StartName = serviceConfig.ServiceStartName;
                    dataService.ServiceType = GetServiceType((uint)serviceConfig.ServiceType);
                    dataService.DesktopInteraction = ((uint)serviceConfig.ServiceType & PInvoke.SERVICE_INTERACTIVE_PROCESS) != 0;
                    dataService.Description = serviceConfig.Description;
                }

                var processId = GetServiceProcessId(serviceHandle);
                if (processId.HasValue && processId.Value != 0)
                {
                    dataService.ProcessId = processId.Value;
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading native service data of service \"{serviceController.ServiceName}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }

        private static unsafe ServiceConfiguration? GetServiceConfiguration(CloseServiceHandleSafeHandle serviceHandle)
        {
            try
            {
                PInvoke.QueryServiceConfig(serviceHandle, Span<byte>.Empty, out uint bytesNeeded);

                if (bytesNeeded == 0)
                    return null;

                var buffer = new byte[bytesNeeded];

                if (PInvoke.QueryServiceConfig(serviceHandle, buffer.AsSpan(), out _))
                {
                    fixed (byte* bufferPtr = buffer)
                    {
                        var configPtr = (QUERY_SERVICE_CONFIGW*)bufferPtr;

                        var config = new ServiceConfiguration
                        {
                            ServiceType = configPtr->dwServiceType,
                            StartType = configPtr->dwStartType,
                            ErrorControl = configPtr->dwErrorControl,
                            BinaryPathName = new string(configPtr->lpBinaryPathName),
                            LoadOrderGroup = new string(configPtr->lpLoadOrderGroup),
                            ServiceStartName = new string(configPtr->lpServiceStartName),
                            DisplayName = new string(configPtr->lpDisplayName),
                            Description = GetServiceDescription(serviceHandle)
                        };

                        return config;
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading service configuration failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static string? GetServiceDescription(CloseServiceHandleSafeHandle serviceHandle)
        {
            try
            {
                PInvoke.QueryServiceConfig2W(serviceHandle, SERVICE_CONFIG.SERVICE_CONFIG_DESCRIPTION, null, out uint bytesNeeded);

                if (bytesNeeded == 0)
                    return null;

                var buffer = new byte[bytesNeeded];
                var bufferSpan = buffer.AsSpan();

                if (PInvoke.QueryServiceConfig2W(serviceHandle, SERVICE_CONFIG.SERVICE_CONFIG_DESCRIPTION, bufferSpan, out _))
                {
                    unsafe
                    {
                        fixed (byte* bufferPtr = buffer)
                        {
                            var descriptionPtr = (SERVICE_DESCRIPTIONW*)bufferPtr;
                            if (descriptionPtr->lpDescription.Value != null)
                            {
                                return new string(descriptionPtr->lpDescription);
                            }
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading service description failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        // Null if the service is not running
        private static uint? GetServiceProcessId(CloseServiceHandleSafeHandle serviceHandle)
        {
            try
            {
                unsafe
                {
                    var buffer = new byte[sizeof(SERVICE_STATUS_PROCESS)];
                    var bufferSpan = buffer.AsSpan();

                    if (PInvoke.QueryServiceStatusEx(serviceHandle, SC_STATUS_TYPE.SC_STATUS_PROCESS_INFO, bufferSpan, out _))
                    {
                        fixed (byte* bufferPtr = buffer)
                        {
                            var statusProcess = (SERVICE_STATUS_PROCESS*)bufferPtr;

                            if (statusProcess->dwCurrentState == SERVICE_STATUS_CURRENT_STATE.SERVICE_RUNNING && statusProcess->dwProcessId != 0)
                            {
                                return statusProcess->dwProcessId;
                            }
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading service process id failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static void CollectExecutableInfo(CyDataService dataService, ICyCoreConfiguration coreConfiguration)
        {
            if (string.IsNullOrWhiteSpace(dataService.StartCommand))
                return;

            try
            {
                var fileName = CyExecutablePath.FromCommandLine(dataService.StartCommand);

                if (fileName == null)
                {
                    return;
                }

                if (!coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Service))
                {
                    return;
                }

                dataService.FileObjectExecutable = CyDataCollectorFileSystemObject.Collect(fileName, coreConfiguration);

                // A service whose executable is missing can be hijacked by placing a file there
                if (dataService.FileObjectExecutable == null)
                {
                    CyLog.Warning($"Executable of service \"{dataService.Name}\" not collected, missing or network path (file: \"{fileName}\")");
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Collection of executable data for service \"{dataService.Name}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }

        // Names only, the services themselves are collected anyway
        private static string[]? GetServiceNames(string serviceName, Func<ServiceController[]> getServices)
        {
            try
            {
                var services = getServices();

                try
                {
                    return services.Length > 0 ? [.. services.Select(service => service.ServiceName)] : null;
                }
                finally
                {
                    foreach (var service in services)
                    {
                        CyCancellation.ThrowIfRequested();

                        service.Dispose();
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading related services of service \"{serviceName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        // E.g. "OwnProcess", "UserShareProcess" (per-user service template), "UserShareProcess (instance)"
        private static string GetServiceType(uint serviceType)
        {
            var name = (serviceType & 0x3F) switch
            {
                0x01 => "KernelDriver",
                0x02 => "FileSystemDriver",
                0x10 => "OwnProcess",
                0x20 => "ShareProcess",
                var other => $"0x{other:X}"
            };

            // SERVICE_USER_SERVICE
            if ((serviceType & 0x40) != 0)
            {
                name = "User" + name;
            }

            // SERVICE_USERSERVICE_INSTANCE
            if ((serviceType & 0x80) != 0)
            {
                name += " (instance)";
            }

            return name;
        }

        private static void CollectDll(CyDataService dataService, ICyCoreConfiguration coreConfiguration)
        {
            var serviceName = dataService.Name;

            if (string.IsNullOrWhiteSpace(serviceName))
                return;

            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default);

                var servicePath = $@"System\CurrentControlSet\Services\{serviceName}";

                // Usually in the Parameters subkey; opened by full path, without elevation some are not accessible
                dataService.DllPath = ReadServiceDll(baseKey, servicePath + @"\Parameters") ?? ReadServiceDll(baseKey, servicePath);

                if (dataService.DllPath != null && coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Service))
                {
                    dataService.FileObjectDll = CyDataCollectorFileSystemObject.Collect(dataService.DllPath, coreConfiguration);

                    if (dataService.FileObjectDll == null)
                    {
                        CyLog.Warning($"Service DLL of service \"{serviceName}\" not collected, missing or network path (file: \"{dataService.DllPath}\")");
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading service DLL of service \"{serviceName}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }

        // A key that is not accessible counts as missing
        private static string? ReadServiceDll(RegistryKey baseKey, string keyPath)
        {
            try
            {
                using var key = baseKey.OpenSubKey(keyPath, false);

                return key?.GetValue("ServiceDll") is string dllPath && !string.IsNullOrWhiteSpace(dllPath) ? dllPath : null;
            }
            catch (Exception e) when (e is SecurityException or UnauthorizedAccessException)
            {
                CyLog.Debug($"Registry key \"HKLM\\{keyPath}\" not accessible (reason: \"{e.ToMessage()}\")");

                return null;
            }
        }

        #region Data Structures

        private sealed record ServiceConfiguration
        {
            public ENUM_SERVICE_TYPE ServiceType { get; init; }
            public SERVICE_START_TYPE StartType { get; init; }
            public SERVICE_ERROR ErrorControl { get; init; }
            public string BinaryPathName { get; init; } = string.Empty;
            public string LoadOrderGroup { get; init; } = string.Empty;
            public string ServiceStartName { get; init; } = string.Empty;
            public string DisplayName { get; init; } = string.Empty;
            public string? Description { get; set; }
        }

        #endregion
    }
}
