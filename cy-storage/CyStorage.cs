using cysirt.foundation;

using static cysirt.kraken.core.ICyCoreConfiguration;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Saves every data set in the chosen output formats. A data set that a format fails to save is saved in its own JSON
    /// file instead: volatile data cannot be collected again.
    /// </summary>
    internal sealed class CyStorage : IDisposable
    {
        private readonly ICyCoreConfiguration _config;
        private readonly string _directoryName;
        private readonly bool _jsonSplit;

        // Files of the data sets in their own JSON file
        private readonly List<string> _files = [];

        private CyStorageProviderJson? _json;
        private CyStorageProviderSqlite? _sqlite;

        // A format could not be started: every data set in its own JSON file as well
        private bool _fallback;

        private CyStorage(ICyCoreConfiguration config, string directoryName, bool jsonSplit)
        {
            _config = config;
            _directoryName = directoryName;
            _jsonSplit = jsonSplit;
        }

        /// <summary>
        /// Starts the formats in the output directory, which must exist.
        /// </summary>
        public static CyStorage Create(ICyCoreConfiguration config, string directoryName)
        {
            var options = config.OutputOptions;
            var compressed = options.HasFlag(OutputOption.Compressed);

            // E.g. a configuration of the core without output format
            if ((options & (OutputOption.Json | OutputOption.JsonSplit | OutputOption.Sqlite)) == 0)
            {
                options |= OutputOption.JsonSplit;
            }

            var storage = new CyStorage(config, directoryName, options.HasFlag(OutputOption.JsonSplit));

            if (options.HasFlag(OutputOption.Sqlite))
            {
                try
                {
                    if (!CySqliteDatabase.IsAvailable)
                    {
                        throw new NotSupportedException("the SQLite library of Windows (winsqlite3.dll, Windows 10 and Windows Server 2016 and later) is not available");
                    }

                    storage._sqlite = CyStorageProviderSqlite.Create(directoryName, compressed);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Creation of database \"{CyStorageProviderSqlite.FileName}\" failed, saving each data set in its own JSON file instead (reason: \"{e.ToMessage()}\")");
                    storage._fallback = true;
                }
            }

            if (options.HasFlag(OutputOption.Json))
            {
                try
                {
                    storage._json = CyStorageProviderJson.Create(directoryName, compressed);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Creation of file \"{CyStorageProviderJson.FileName}\" failed, saving each data set in its own JSON file instead (reason: \"{e.ToMessage()}\")");
                    storage._fallback = true;
                }
            }

            return storage;
        }

        /// <returns>False if a format failed, the data set is saved in its own JSON file then.</returns>
        /// <exception cref="IOException">The data set could not be saved at all.</exception>
        public async Task<bool> SaveAsync(ICyDataContainer container)
        {
            var complete = !_fallback;
            var split = _jsonSplit || _fallback;

            if (_sqlite != null)
            {
                try
                {
                    _sqlite.Save(container);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Saving {container.Name} data to database failed, saving it in its own JSON file instead (reason: \"{e.ToMessage()}\")");
                    complete = false;
                    split = true;
                }
            }

            if (_json != null)
            {
                try
                {
                    await _json.SaveAsync(container).ConfigureAwait(false);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Saving {container.Name} data to part file failed, saving it in its own JSON file instead (reason: \"{e.ToMessage()}\")");
                    complete = false;
                    split = true;
                }
            }

            if (split)
            {
                _files.Add(await CyStorageProviderJsonSplit.SaveAsync(_directoryName, _config, container).ConfigureAwait(false));
            }

            return complete;
        }

        /// <summary>
        /// Removes everything the formats wrote, for a cancelled collection; files that were there before stay.
        /// </summary>
        public void Remove()
        {
            var removed = _files.Count(DeleteFile);

            if (_json != null)
            {
                removed += _json.Remove();
                _json = null;
            }

            if (_sqlite != null)
            {
                removed += _sqlite.Remove();
                _sqlite = null;
            }

            CyLog.Information($"Output of the cancelled collection removed (files: {removed})");
        }

        /// <returns>False if it did not exist or cannot be deleted (logged).</returns>
        public static bool DeleteFile(string fileName)
        {
            try
            {
                if (!File.Exists(fileName))
                {
                    return false;
                }

                File.Delete(fileName);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Deletion of file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                return false;
            }
        }

        /// <summary>
        /// Deletes a directory of kraken with its content.
        /// </summary>
        public static void DeleteDirectory(string directoryName)
        {
            try
            {
                if (Directory.Exists(directoryName))
                {
                    Directory.Delete(directoryName, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Deletion of directory \"{directoryName}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }

        /// <summary>
        /// Completes the single files (joins the JSON parts, indexes the database, compresses).
        /// </summary>
        public async Task CompleteAsync()
        {
            if (_json != null)
            {
                try
                {
                    await _json.CompleteAsync().ConfigureAwait(false);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Completion of file \"{CyStorageProviderJson.FileName}\" failed (reason: \"{e.ToMessage()}\")");
                }

                _json = null;
            }

            if (_sqlite != null)
            {
                try
                {
                    _sqlite.Complete();
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    CyLog.Error($"Completion of database \"{CyStorageProviderSqlite.FileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
                finally
                {
                    _sqlite.Dispose();
                    _sqlite = null;
                }
            }
        }

        public void Dispose()
        {
            _sqlite?.Dispose();
            _sqlite = null;
        }
    }
}
