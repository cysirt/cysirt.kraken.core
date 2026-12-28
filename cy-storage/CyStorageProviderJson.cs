using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Saves all data sets in one JSON file, the data of each data set under its name. The data sets are written to part
    /// files first and joined at the end: an interrupted collection keeps the parts.
    /// </summary>
    internal sealed class CyStorageProviderJson
    {
        public const string FileName = CyStorageFileNames.Json;

        private const string PartDirectory = ".kraken-json";
        private const string ZipFileExtension = ".zip";

        private readonly string _fileName;
        private readonly string _partDirectory;
        private readonly bool _compressed;
        private readonly List<(string Name, string File)> _parts = [];

        private CyStorageProviderJson(string directoryName, bool compressed)
        {
            _fileName = Path.Combine(directoryName, FileName);
            _partDirectory = Path.Combine(directoryName, PartDirectory);
            _compressed = compressed;
        }

        /// <summary>
        /// Creates the folder of the parts in the output directory, replacing the parts of a previous collection.
        /// </summary>
        public static CyStorageProviderJson Create(string directoryName, bool compressed)
        {
            var provider = new CyStorageProviderJson(directoryName, compressed);

            if (Directory.Exists(provider._partDirectory))
            {
                Directory.Delete(provider._partDirectory, recursive: true);
            }

            Directory.CreateDirectory(provider._partDirectory);

            return provider;
        }

        /// <summary>
        /// Saves the data of a data set as part file.
        /// </summary>
        public async Task SaveAsync(ICyDataContainer container)
        {
            var name = container.Name!;
            var part = Path.Combine(_partDirectory, $"{_parts.Count:D2}-{name}.json");
            var timer = Stopwatch.StartNew();

            CyLog.Information($"Saving {name} data to part file \"{part}\"");

            var data = CyJsonContext.Output.GetTypeInfo(container.GetType())!.Properties.Single(property => property.Name == "data");

            await using (var stream = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 64 * 1024, useAsync: true))
            {
                await JsonSerializer.SerializeAsync(stream, data.Get!(container), CyJsonContext.Output.GetTypeInfo(data.PropertyType)!).ConfigureAwait(false);
            }

            _parts.Add((name, part));

            CyLog.Information($"Saving {name} data to part file \"{part}\" completed (duration: \"{timer.ToDuration()}\")");
        }

        /// <summary>
        /// Joins the parts to the JSON file, compressed directly into the zip file; the parts are kept if it fails.
        /// </summary>
        public async Task CompleteAsync()
        {
            var outputFile = _compressed ? _fileName + ZipFileExtension : _fileName;
            var timer = Stopwatch.StartNew();

            CyLog.Information($"Joining {_parts.Count} part files to file \"{outputFile}\"");

            try
            {
                await using var output = new FileStream(outputFile, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 64 * 1024, useAsync: true);

                if (_compressed)
                {
                    // Disposed before the file stream: writes the central directory
                    using var zipArchive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
                    await using var entry = zipArchive.CreateEntry(FileName, CompressionLevel.Optimal).Open();

                    await JoinAsync(entry).ConfigureAwait(false);
                }
                else
                {
                    await JoinAsync(output).ConfigureAwait(false);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Joining part files to file \"{outputFile}\" failed, keeping the part files in \"{_partDirectory}\" (reason: \"{e.ToMessage()}\")");

                File.Delete(outputFile);

                return;
            }

            Directory.Delete(_partDirectory, recursive: true);

            CyLog.Information($"Joining {_parts.Count} part files to file \"{outputFile}\" completed (duration: \"{timer.ToDuration()}\")");
        }

        /// <summary>
        /// Deletes the parts, for a cancelled collection.
        /// </summary>
        /// <returns>The number of deleted files.</returns>
        public int Remove()
        {
            var removed = _parts.Count(part => CyStorage.DeleteFile(part.File));

            CyStorage.DeleteDirectory(_partDirectory);

            return removed;
        }

        // The parts are JSON values: copied without parsing
        private async Task JoinAsync(Stream output)
        {
            await output.WriteAsync("{"u8.ToArray()).ConfigureAwait(false);

            for (var index = 0; index < _parts.Count; index++)
            {
                var (name, part) = _parts[index];
                var property = (index > 0 ? "," : "") + $"\"{JsonEncodedText.Encode(name, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\":";

                await output.WriteAsync(Encoding.UTF8.GetBytes(property)).ConfigureAwait(false);

                await using var input = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 64 * 1024, useAsync: true);

                await input.CopyToAsync(output).ConfigureAwait(false);
            }

            await output.WriteAsync("}"u8.ToArray()).ConfigureAwait(false);
        }
    }
}
