namespace cysirt.kraken.core
{
    /// <summary>
    /// Result of a collection run.
    /// </summary>
    /// <param name="Completed">False if the collection could not be run (e.g. the output directory is not writable) or was cancelled.</param>
    /// <param name="Succeeded">Collectors that collected and saved their data.</param>
    /// <param name="Failed">Collectors that failed or returned no data.</param>
    /// <param name="Cancelled">Cancelled: the output of the run is removed.</param>
    public sealed record CyCoreResult(bool Completed, int Succeeded, int Failed, bool Cancelled = false)
    {
        public static CyCoreResult NotCompleted { get; } = new(false, 0, 0);

        /// <summary>
        /// Run completely and all collectors succeeded.
        /// </summary>
        public bool IsSuccess => Completed && Failed == 0;
    }
}
