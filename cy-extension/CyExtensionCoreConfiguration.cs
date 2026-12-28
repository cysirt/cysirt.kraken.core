namespace cysirt.kraken.core
{
    internal static class CyExtensionCoreConfiguration
    {
        /// <summary>
        /// False if the data set is collected without file objects (see <see cref="ICyCoreConfiguration.NoFileObjects"/>).
        /// </summary>
        public static bool HasFileObjects(this ICyCoreConfiguration coreConfiguration, ICyCoreConfiguration.CollectOption dataSet) =>
            (coreConfiguration.NoFileObjects & dataSet) == 0;
    }
}
