namespace cysirt.kraken.core
{
    /// <summary>
    /// Execution data of a program from a prefetch file.
    /// </summary>
    public interface ICyDataPrefetchEntry
    {
        /// <summary>Win32 path if it could be resolved, otherwise as recorded.</summary>
        string? FileName { get; }

        ICyDataFileSystemObject? FileObjectExecutable { get; }

        /// <summary>As recorded.</summary>
        string? Executable { get; }

        /// <summary>As recorded in the prefetch header.</summary>
        int ExecutableSize { get; }

        /// <summary>Up to eight.</summary>
        string[]? LastRunTimes { get; }

        int RunCount { get; }

        /// <summary>
        /// Files loaded within the first seconds of the run (device paths), shows e.g. DLLs loaded from unusual locations.
        /// </summary>
        string[]? ReferencedFiles { get; }

        /// <summary>The existing referenced files, by the path as recorded.</summary>
        Dictionary<string, ICyDataFileSystemObject>? FileObjectsReferenced { get; }
    }
}
