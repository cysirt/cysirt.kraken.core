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

        int Id { get; }

        int ParentId { get; }

        int SessionId { get; }

        string? StartTime { get; }

        string? MainWindowTitle { get; }

        ICyDataProcessAccount? Account { get; }

        /// <summary>The executable, collected from <see cref="FileName"/> if the process cannot be read.</summary>
        ICyDataModule? Module { get; }

        ICyDataModule[]? Modules { get; }
    }
}
