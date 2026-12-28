namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects one data set.
    /// </summary>
    public interface ICyDataCollector
    {
        /// <summary>
        /// Name of the data set, e.g. "tcp-connection", also the output file name and log scope.
        /// </summary>
        string Name { get; }

        /// <returns>Null if the data could not be collected (the collector counts as failed).</returns>
        ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration);
    }
}
