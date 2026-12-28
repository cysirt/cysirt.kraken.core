namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns categories "Services" and "Drivers" from the registry, also those not running or not loaded.
    /// </summary>
    internal abstract class CyDataCollectorAutoStartServiceBase : CyDataCollectorAutoStartCategory
    {
        private const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

        // Kernel driver, file system driver, adapter, recognizer driver
        private const int DriverTypes = 0x01 | 0x02 | 0x04 | 0x08;

        // Own process, share process (also with the user service flags)
        private const int ServiceTypes = 0x10 | 0x20;

        // Not listed by Autoruns
        private const int RecognizerDriver = 0x08;

        private const int StartDisabled = 4;

        protected abstract bool CollectDrivers { get; }

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            using var servicesKey = context.Machine.Open(ServicesKey);

            if (servicesKey == null)
            {
                return;
            }

            foreach (var serviceName in servicesKey.GetSubKeyNames())
            {
                CyCancellation.ThrowIfRequested();

                using var serviceKey = servicesKey.OpenSubKey(serviceName);

                if (serviceKey?.GetValue("Type") is not int type)
                {
                    continue;
                }

                var isDriver = (type & DriverTypes) != 0;
                var isService = (type & ServiceTypes) != 0;

                if (CollectDrivers ? !isDriver : !isService)
                {
                    continue;
                }

                var launchString = serviceKey.GetValue("ImagePath") as string;

                if (string.IsNullOrWhiteSpace(launchString))
                {
                    // Drivers without image path are loaded from System32\Drivers\<name>.sys; services need an image path
                    if (!isDriver || type == RecognizerDriver)
                    {
                        continue;
                    }

                    launchString = Path.Combine(Environment.SystemDirectory, "Drivers", serviceName + ".sys");
                }

                var enabled = serviceKey.GetValue("Start") is not int start || start != StartDisabled;

                // Of services hosted by svchost.exe or lsass.exe the service DLL
                var imagePath = isDriver
                    ? CyExecutablePath.FromCommandLine(launchString)
                    : GetServiceDll(serviceKey) is { } serviceDll ? CyExecutablePath.FromModuleName(serviceDll) : CyExecutablePath.FromLaunchString(launchString);

                context.Add(Name, servicesKey.Path, serviceName, launchString, imagePath, enabled, serviceKey.LastWriteTime);
            }

            if (CollectDrivers)
            {
                CollectValues(context, context.Machine, null, @"Software\Microsoft\Windows NT\CurrentVersion\Font Drivers", CyDataCollectorAutoStartValueKind.Module);
            }
        }

        private static string? GetServiceDll(ICyRegistryKey serviceKey)
        {
            using var parameters = serviceKey.OpenSubKey("Parameters");

            return parameters?.GetValue("ServiceDll") as string ?? serviceKey.GetValue("ServiceDll") as string;
        }
    }

    internal sealed class CyDataCollectorAutoStartServices : CyDataCollectorAutoStartServiceBase
    {
        public override string Name => "Services";

        protected override bool CollectDrivers => false;
    }

    internal sealed class CyDataCollectorAutoStartDrivers : CyDataCollectorAutoStartServiceBase
    {
        public override string Name => "Drivers";

        protected override bool CollectDrivers => true;
    }
}
