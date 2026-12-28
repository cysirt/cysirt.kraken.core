namespace cysirt.kraken.core
{
    internal class CyDataAmCacheProgramNew : ICyDataAmCacheProgramNew
    {
        public string? BundleManifestPath { get; set; }
        public ICyDataFileSystemObject? FileObjectBundleManifest { get; set; }
        public bool HiddenArp { get; set; }
        public bool InboxModernApp { get; set; }
        public string? InstallDate { get; set; }
        public string? InstallDateArpLastModified { get; set; }
        public string? InstallDateMsi { get; set; }
        public string? InstallDateFromLinkFile { get; set; }
        public int Language { get; set; }
        public string? ManifestPath { get; set; }
        public ICyDataFileSystemObject? FileObjectManifest { get; set; }
        public string? MsiPackageCode { get; set; }
        public string? MsiProductCode { get; set; }
        public string? Name { get; set; }
        public string? OsVersionAtInstallTime { get; set; }
        public string? PackageFullName { get; set; }
        public string? ProgramId { get; set; }
        public string? ProgramInstanceId { get; set; }
        public string? Publisher { get; set; }
        public string? RegistryKeyPath { get; set; }
        public string? RootDirPath { get; set; }
        public string? Source { get; set; }
        public string? StoreAppType { get; set; }
        public string? Type { get; set; }
        public string? UninstallString { get; set; }
        public ICyDataFileSystemObject? FileObjectUninstall { get; set; }
        public string? Version { get; set; }
        public string? Manufacturer { get; set; }
        public string? KeyLastWriteTimestamp { get; set; }
        public ICyDataAmCacheFileNew[]? Files { get; set; }
    }
}
