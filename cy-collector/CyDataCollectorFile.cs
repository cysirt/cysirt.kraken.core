using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorFile
    {
        /// <returns>Null if the file does not exist or the collection failed.</returns>
        public static ICyDataFile? Collect(string fileName)
        {
            fileName = CyFileForensic.NormalizePath(fileName);

            if (File.Exists(fileName))
            {
                try
                {
                    // Hashed once per file, also for concurrent collectors
                    return CyCacheFile.GetOrAdd(fileName, key =>
                    {
                        var fileInfo = new FileInfo(key);

                        return new CyDataFile
                        {
                            Name = fileInfo.Name,
                            FileName = key,
                            Attributes = fileInfo.Attributes.ToString(),
                            Size = fileInfo.Length,
                            Times = CyDataCollectorFileTime.Collect(key),
                            Hashes = CyDataCollectorHash.Collect(key)
                        };
                    });
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of file data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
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
