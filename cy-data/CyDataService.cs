namespace cysirt.kraken.core
{
    internal class CyDataService : ICyDataService
    {
        public string? Name { get; set; }
        public string? DisplayName { get; set; }
        public string? Description { get; set; }
        public string? ServiceType { get; set; }
        public string[]? DependentServices { get; set; }
        public string[]? Dependencies { get; set; }
        public bool DesktopInteraction { get; set; }
        public string? DllPath { get; set; }
        public ICyDataFileSystemObject? FileObjectDll { get; set; }
        public ICyDataFileSystemObject? FileObjectExecutable { get; set; }
        public ICyDataProcessReference? Process { get; set; }
        public uint ProcessId { get; set; }
        public string? StartCommand { get; set; }
        public bool Started { get; set; }
        public string? StartMode { get; set; }
        public string? StartName { get; set; }
        public string? Status { get; set; }
    }
}
