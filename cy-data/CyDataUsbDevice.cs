namespace cysirt.kraken.core
{
    internal class CyDataUsbDevice : ICyDataUsbDevice
    {
        public string? DeviceId { get; set; }
        public string? Name { get; set; }
        public string? Manufacturer { get; set; }
        public string? Class { get; set; }
        public string? Service { get; set; }
        public string? VendorId { get; set; }
        public string? ProductId { get; set; }
        public string? SerialNumber { get; set; }
        public string? ContainerId { get; set; }
        public bool Connected { get; set; }
        public string? FirstInstallTime { get; set; }
        public string? InstallTime { get; set; }
        public string? LastArrivalTime { get; set; }
        public string? LastRemovalTime { get; set; }
    }
}
