using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorModule
    {
        /// <returns>Null if the file does not exist or the collection failed.</returns>
        public static ICyDataModule? Collect(string fileName, ICyCoreConfiguration coreConfiguration)
        {
            fileName = CyFileForensic.NormalizePath(fileName);

            if (File.Exists(fileName))
            {
                try
                {
                    // Once per file, also for concurrent collectors
                    return CyCacheModule.GetOrAdd(fileName, key =>
                    {
                        // Between the steps: each reads the whole file, seconds for large files
                        var file = CyDataCollectorFile.Collect(key);
                        var fileVersionInformation = CyDataCollectorFileVersionInformation.Collect(key);

                        CyCancellation.ThrowIfRequested();

                        var portableExecutable = CyDataCollectorPortableExecutable.Collect(key, coreConfiguration);

                        CyCancellation.ThrowIfRequested();

                        return new CyDataModule
                        {
                            File = file,
                            FileVersionInformation = fileVersionInformation,
                            PortableExecutable = portableExecutable,
                            Authenticode = CyDataCollectorAuthenticode.Collect(key)
                        };
                    });
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of module data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
            else
            {
                CyLog.Warning($"File \"{fileName}\" does not exist");
            }

            return null;
        }
    }
}
