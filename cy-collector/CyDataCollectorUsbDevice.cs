using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Devices.Properties;
using Windows.Win32.Foundation;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the USB devices known to Windows, connected or not, with the times of their installation and last connection.
    /// </summary>
    internal partial class CyDataCollectorUsbDevice : ICyDataCollector
    {
        private const string DataName = "usb-device";

        // Container of devices that belong to the machine itself
        private static readonly Guid MachineContainer = new("00000000-0000-0000-ffff-ffffffffffff");

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var devices = new List<CyDataUsbDevice>();

            try
            {
                devices.AddRange(CollectDevices("USB"));
                devices.AddRange(CollectDevices("USBSTOR"));

                // Disks of USB attached SCSI devices and the volume names of portable devices, assigned by their container
                var containers = devices.Select(device => device.ContainerId).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var enumerator in new[] { "SCSI", @"SWD\WPDBUSENUM" })
                {
                    devices.AddRange(CollectDevices(enumerator).Where(device => device.ContainerId != null && containers.Contains(device.ContainerId)));
                }

                CompleteIds(devices);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataUsbDevice>>
            {
                Name = DataName,
                Data = devices.Count > 0 ? [.. devices] : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (devices: {devices.Count}, duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static List<CyDataUsbDevice> CollectDevices(string enumerator)
        {
            var devices = new List<CyDataUsbDevice>();

            foreach (var deviceId in GetDeviceIds(enumerator))
            {
                CyCancellation.ThrowIfRequested();

                var connected = Locate(deviceId, CM_LOCATE_DEVNODE_FLAGS.CM_LOCATE_DEVNODE_NORMAL, out var device);

                // Phantom: not connected
                if (!connected && !Locate(deviceId, CM_LOCATE_DEVNODE_FLAGS.CM_LOCATE_DEVNODE_PHANTOM, out device))
                {
                    CyLog.Debug($"USB device \"{deviceId}\" not found");
                    continue;
                }

                var match = RegExUsbId().Match(deviceId);

                devices.Add(new CyDataUsbDevice
                {
                    DeviceId = deviceId,
                    Name = GetString(device, PInvoke.DEVPKEY_Device_FriendlyName) ?? GetString(device, PInvoke.DEVPKEY_Device_DeviceDesc),
                    Manufacturer = GetString(device, PInvoke.DEVPKEY_Device_Manufacturer),
                    Class = GetString(device, PInvoke.DEVPKEY_Device_Class),
                    Service = GetString(device, PInvoke.DEVPKEY_Device_Service),
                    VendorId = match.Success ? match.Groups[1].Value.ToUpperInvariant() : null,
                    ProductId = match.Success ? match.Groups[2].Value.ToUpperInvariant() : null,
                    SerialNumber = GetSerialNumber(deviceId),
                    ContainerId = GetProperty(device, PInvoke.DEVPKEY_Device_ContainerId) is { Length: 16 } id && new Guid(id) is var containerId && containerId != MachineContainer
                        ? containerId.ToString("D")
                        : null,
                    Connected = connected,
                    FirstInstallTime = GetTime(device, PInvoke.DEVPKEY_Device_FirstInstallDate),
                    InstallTime = GetTime(device, PInvoke.DEVPKEY_Device_InstallDate),
                    LastArrivalTime = GetTime(device, PInvoke.DEVPKEY_Device_LastArrivalDate),
                    LastRemovalTime = GetTime(device, PInvoke.DEVPKEY_Device_LastRemovalDate)
                });
            }

            return devices;
        }

        // Only the USB device itself has the vendor and product id, not e.g. its disk
        private static void CompleteIds(List<CyDataUsbDevice> devices)
        {
            var sources = devices.Where(device => device.VendorId != null && device.ContainerId != null)
                .GroupBy(device => device.ContainerId!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var device in devices)
            {
                if (device.VendorId == null && device.ContainerId != null && sources.TryGetValue(device.ContainerId, out var source))
                {
                    device.VendorId = source.VendorId;
                    device.ProductId = source.ProductId;
                }
            }
        }

        private static unsafe List<string> GetDeviceIds(string enumerator)
        {
            const uint filter = PInvoke.CM_GETIDLIST_FILTER_ENUMERATOR;

            if (PInvoke.CM_Get_Device_ID_List_Size(out var length, enumerator, filter) != CONFIGRET.CR_SUCCESS || length <= 1)
            {
                return [];
            }

            var buffer = new char[length];

            CONFIGRET result;

            fixed (char* bufferPtr = buffer)
            {
                result = PInvoke.CM_Get_Device_ID_List(enumerator, new PZZWSTR(bufferPtr), length, filter);
            }

            if (result != CONFIGRET.CR_SUCCESS)
            {
                CyLog.Warning($"Reading the devices of \"{enumerator}\" failed (reason: \"{result}\")");

                return [];
            }

            return [.. new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)];
        }

        private static unsafe bool Locate(string deviceId, CM_LOCATE_DEVNODE_FLAGS flags, out uint device)
        {
            fixed (char* deviceIdPtr = deviceId)
            {
                return PInvoke.CM_Locate_DevNode(out device, new PWSTR(deviceIdPtr), flags) == CONFIGRET.CR_SUCCESS;
            }
        }

        private static byte[]? GetProperty(uint device, DEVPROPKEY key)
        {
            uint length = 0;

            PInvoke.CM_Get_DevNode_Property(device, key, out _, Span<byte>.Empty, ref length, 0);

            if (length == 0)
            {
                return null;
            }

            var buffer = new byte[length];

            return PInvoke.CM_Get_DevNode_Property(device, key, out _, buffer, ref length, 0) == CONFIGRET.CR_SUCCESS ? buffer : null;
        }

        private static string? GetString(uint device, DEVPROPKEY key) =>
            GetProperty(device, key) is { } value && Encoding.Unicode.GetString(value).TrimEnd('\0') is { Length: > 0 } text ? text : null;

        private static string? GetTime(uint device, DEVPROPKEY key) =>
            GetProperty(device, key) is { Length: 8 } value && BitConverter.ToInt64(value) is > 0 and var fileTime ? DateTimeOffset.FromFileTime(fileTime).ToStringIso() : null;

        // Generated by Windows if the second character is "&"; disks have the logical unit appended ("...&0")
        private static string? GetSerialNumber(string deviceId)
        {
            var instance = deviceId[(deviceId.LastIndexOf('\\') + 1)..];

            if (!deviceId.StartsWith("USB", StringComparison.OrdinalIgnoreCase) || instance.Length < 2 || instance[1] == '&')
            {
                return null;
            }

            var separator = instance.LastIndexOf('&');

            return separator > 0 && deviceId.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase) ? instance[..separator] : instance;
        }

        [GeneratedRegex(@"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex RegExUsbId();
    }
}
