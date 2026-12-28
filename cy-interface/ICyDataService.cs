namespace cysirt.kraken.core
{
    /// <summary>
    /// A Windows service.
    /// </summary>
    public interface ICyDataService
    {
        string? Name { get; }

        string? DisplayName { get; }

        string? Description { get; }

        /// <summary>
        /// E.g. "OwnProcess", "ShareProcess" (svchost), "UserShareProcess" (per-user service template, "(instance)" for the
        /// instance of a logged on user).
        /// </summary>
        string? ServiceType { get; }

        string[]? DependentServices { get; }

        string[]? Dependencies { get; }

        bool DesktopInteraction { get; }

        /// <summary>ServiceDll of services hosted by svchost.</summary>
        string? DllPath { get; }

        ICyDataFileSystemObject? FileObjectDll { get; }

        /// <summary>The executable of the start command.</summary>
        ICyDataFileSystemObject? FileObjectExecutable { get; }

        /// <summary>Details in the process data.</summary>
        ICyDataProcessReference? Process { get; }

        uint ProcessId { get; }

        /// <summary>Image path.</summary>
        string? StartCommand { get; }

        bool Started { get; }

        /// <summary>E.g. "Automatic", "Manual", "Disabled".</summary>
        string? StartMode { get; }

        /// <summary>Account the service runs under.</summary>
        string? StartName { get; }

        /// <summary>E.g. "Running", "Stopped".</summary>
        string? Status { get; }
    }
}
