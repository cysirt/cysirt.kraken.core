namespace cysirt.kraken.core
{
    /// <summary>
    /// A running process.
    /// </summary>
    public interface ICyDataProcess
    {
        string? Name { get; }

        /// <summary>Full path of the executable, also of protected processes.</summary>
        string? FileName { get; }

        /// <summary>Null if the process cannot be opened; can contain passwords.</summary>
        string? CommandLine { get; }

        int Id { get; }

        int ParentId { get; }

        int SessionId { get; }

        string? StartTime { get; }

        string? MainWindowTitle { get; }

        ICyDataProcessAccount? Account { get; }

        /// <summary>E.g. "Medium", "High" (elevated), "System".</summary>
        string? IntegrityLevel { get; }

        /// <summary>Logon session, as in the event log, e.g. "0x3e7".</summary>
        string? LogonId { get; }

        /// <summary>The executable, collected from <see cref="FileName"/> if the process cannot be read.</summary>
        ICyDataModule? Module { get; }

        /// <summary>All loaded modules, also without file objects and of files deleted since.</summary>
        string[]? ModulePaths { get; }

        ICyDataModule[]? Modules { get; }
    }
}
