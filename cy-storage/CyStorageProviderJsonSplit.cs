using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Saves each data set in its own JSON file, optionally compressed.
    /// </summary>
    internal static class CyStorageProviderJsonSplit
    {
        private const string FileExtension = ".json";
        private const string ZipFileExtension = ".zip";

        private static readonly CyJsonContext JsonContext = CyJsonContext.Output;

        /// <summary>
        /// Saves a data container; if the zip file fails (e.g. not enough space), uncompressed: volatile data cannot be
        /// collected again.
        /// </summary>
        /// <returns>The written file.</returns>
        public static async Task<string> SaveAsync(string directoryName, ICyCoreConfiguration coreConfiguration, ICyDataContainer container)
        {
            ArgumentNullException.ThrowIfNull(directoryName);
            ArgumentNullException.ThrowIfNull(coreConfiguration);
            ArgumentNullException.ThrowIfNull(container);
            ArgumentException.ThrowIfNullOrWhiteSpace(container.Name, nameof(container.Name));

            Directory.CreateDirectory(directoryName);

            var fileName = CreateFileName(directoryName, container);
            var timer = Stopwatch.StartNew();

            if (ShouldCompress(coreConfiguration))
            {
                var zipFileName = fileName + ZipFileExtension;

                CyLog.Information($"Saving {container.Name} data to zip file \"{zipFileName}\"");

                try
                {
                    await SerializeToZipFileAsync(zipFileName, Path.GetFileName(fileName), container).ConfigureAwait(false);

                    CyLog.Information($"Saving {container.Name} data to zip file \"{zipFileName}\" completed (duration: \"{timer.ToDuration()}\")");

                    return zipFileName;
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Warning($"Saving {container.Name} data to zip file \"{zipFileName}\" failed, saving it uncompressed (reason: \"{e.ToMessage()}\")");

                    await CleanupPartialFileAsync(zipFileName).ConfigureAwait(false);
                }
            }

            CyLog.Information($"Saving {container.Name} data to file \"{fileName}\"");

            try
            {
                await SerializeToFileAsync(fileName, container).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                CyLog.Error($"Saving {container.Name} data to file \"{fileName}\" failed (duration: \"{timer.ToDuration()}\", reason: \"{e.ToMessage()}\")");

                await CleanupPartialFileAsync(fileName).ConfigureAwait(false);

                throw;
            }

            CyLog.Information($"Saving {container.Name} data to file \"{fileName}\" completed (duration: \"{timer.ToDuration()}\")");

            return fileName;
        }

        private static async Task SerializeToFileAsync(string fileName, ICyDataContainer container)
        {
            await using var fileStream = CreateFile(fileName);

            await JsonSerializer.SerializeAsync(fileStream, container, JsonContext.ICyDataContainer).ConfigureAwait(false);

            await fileStream.FlushAsync().ConfigureAwait(false);
        }

        // Directly into the zip file: an uncompressed file first would need twice the space
        private static async Task SerializeToZipFileAsync(string zipFileName, string entryName, ICyDataContainer container)
        {
            await using var zipFileStream = CreateFile(zipFileName);

            // Disposed before the file stream: writes the central directory
            using (var zipArchive = new ZipArchive(zipFileStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                // A fraction of the time of SmallestSize for JSON files of several GB (USN journal)
                var entry = zipArchive.CreateEntry(entryName, CompressionLevel.Optimal);

                await using var entryStream = entry.Open();

                await JsonSerializer.SerializeAsync(entryStream, container, JsonContext.ICyDataContainer).ConfigureAwait(false);
            }

            await zipFileStream.FlushAsync().ConfigureAwait(false);
        }

        private static FileStream CreateFile(string fileName)
        {
            return new FileStream(
                fileName,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true);
        }

        private static bool ShouldCompress(ICyCoreConfiguration coreConfiguration)
        {
            return (coreConfiguration.OutputOptions & ICyCoreConfiguration.OutputOption.Compressed) != 0;
        }

        private static async Task CleanupPartialFileAsync(string fileName)
        {
            if (File.Exists(fileName))
            {
                try
                {
                    // Lets the file handles be released
                    await Task.Delay(100).ConfigureAwait(false);
                    File.Delete(fileName);
                }
                catch (Exception e)
                {
                    CyLog.Warning($"Deletion of partial file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
        }

        private static string CreateFileName(string directoryName, ICyDataContainer container)
        {
            var fileName = container.Name + FileExtension;

            return Path.Combine(directoryName, fileName);
        }
    }
}
