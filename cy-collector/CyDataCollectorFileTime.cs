using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorFileTime
    {
        /// <summary>
        /// Collects the time stamps as they were before the collection read the file (see <see cref="CyFileForensic.GetTimes"/>).
        /// </summary>
        /// <returns>Null if the file does not exist or the collection failed.</returns>
        public static ICyDataFileTime? Collect(string fileName)
        {
            if (File.Exists(fileName))
            {
                try
                {
                    var times = CyFileForensic.GetTimes(fileName);

                    var resultData = new CyDataFileTime
                    {
                        CreationTime = times.CreationTime.ToStringIso(),
                        LastAccessTime = times.LastAccessTime.ToStringIso(),
                        LastWriteTime = times.LastWriteTime.ToStringIso()
                    };

                    return resultData;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of time data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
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
