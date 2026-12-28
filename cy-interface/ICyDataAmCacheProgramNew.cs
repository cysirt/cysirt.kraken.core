namespace cysirt.kraken.core
{
    /// <summary>
    /// A program entry of the AmCache hive (new format, InventoryApplication).
    /// </summary>
    public interface ICyDataAmCacheProgramNew
    {
        /// <summary>Packaged apps.</summary>
        string? BundleManifestPath { get; }

        ICyDataFileSystemObject? FileObjectBundleManifest { get; }

        /// <summary>Hidden in "Programs and Features".</summary>
        bool HiddenArp { get; }

        /// <summary>Packaged app shipped with Windows.</summary>
        bool InboxModernApp { get; }

        string? InstallDate { get; }

        /// <summary>Last modification of the uninstall entry.</summary>
        string? InstallDateArpLastModified { get; }

        /// <summary>Recorded by Windows Installer.</summary>
        string? InstallDateMsi { get; }

        /// <summary>Derived from a link file.</summary>
        string? InstallDateFromLinkFile { get; }

        int Language { get; }

        /// <summary>Packaged apps.</summary>
        string? ManifestPath { get; }

        ICyDataFileSystemObject? FileObjectManifest { get; }

        string? MsiPackageCode { get; }

        string? MsiProductCode { get; }

        string? Name { get; }

        string? OsVersionAtInstallTime { get; }

        /// <summary>Packaged apps.</summary>
        string? PackageFullName { get; }

        string? ProgramId { get; }

        string? ProgramInstanceId { get; }

        string? Publisher { get; }

        /// <summary>Uninstall registry key.</summary>
        string? RegistryKeyPath { get; }

        /// <summary>Installation directory.</summary>
        string? RootDirPath { get; }

        /// <summary>Installation source, e.g. "Msi", "AddRemoveProgram".</summary>
        string? Source { get; }

        string? StoreAppType { get; }

        /// <summary>E.g. "Application".</summary>
        string? Type { get; }

        string? UninstallString { get; }

        /// <summary>The uninstaller of the uninstall command line, not for Windows Installer (msiexec).</summary>
        ICyDataFileSystemObject? FileObjectUninstall { get; }

        string? Version { get; }

        string? Manufacturer { get; }

        /// <summary>Last write time of the registry key of the entry.</summary>
        string? KeyLastWriteTimestamp { get; }

        ICyDataAmCacheFileNew[]? Files { get; }
    }
}
