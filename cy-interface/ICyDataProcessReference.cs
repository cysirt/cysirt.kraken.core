namespace cysirt.kraken.core
{
    /// <summary>
    /// Reference to a process, the full data is in the process data (matched by the process id).
    /// </summary>
    public interface ICyDataProcessReference
    {
        int Id { get; }

        /// <summary>E.g. "svchost".</summary>
        string? Name { get; }

        /// <summary>Full path of the executable, if it could be read.</summary>
        string? FileName { get; }
    }
}
