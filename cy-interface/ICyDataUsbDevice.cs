namespace cysirt.kraken.core
{
    /// <summary>
    /// A USB device, also one that is not connected anymore.
    /// </summary>
    public interface ICyDataUsbDevice
    {
        /// <summary>Instance id, starts with "USB\" or "USBSTOR\".</summary>
        string? DeviceId { get; }

        string? Name { get; }

        string? Manufacturer { get; }

        /// <summary>E.g. "DiskDrive", "HIDClass".</summary>
        string? Class { get; }

        string? Service { get; }

        /// <summary>E.g. "0781", of the USB device.</summary>
        string? VendorId { get; }

        string? ProductId { get; }

        /// <summary>Null if Windows generated it.</summary>
        string? SerialNumber { get; }

        /// <summary>The same for all functions of a device.</summary>
        string? ContainerId { get; }

        bool Connected { get; }

        string? FirstInstallTime { get; }

        string? InstallTime { get; }

        /// <summary>Last connected.</summary>
        string? LastArrivalTime { get; }

        string? LastRemovalTime { get; }
    }
}
