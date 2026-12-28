using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// A working copy of a browser history database: the live database is never opened by SQLite, which changes the files it opens.
    /// The copy is deleted after reading.
    /// </summary>
    internal sealed class CyDataCollectorBrowserHistoryDatabase : IDisposable
    {
        // Recent changes that are not yet in the database file
        private static readonly string[] CompanionSuffixes = ["-journal", "-wal"];

        private readonly string _workingDirectory;

        private CyDataCollectorBrowserHistoryDatabase(string workingDirectory, string workingFile)
        {
            _workingDirectory = workingDirectory;
            WorkingFile = workingFile;
        }

        /// <summary>To be opened with SQLite.</summary>
        public string WorkingFile { get; }

        /// <summary>
        /// Copies a database with its journal or write-ahead log.
        /// </summary>
        public static CyDataCollectorBrowserHistoryDatabase Copy(string databaseFile, string workingRoot)
        {
            var workingDirectory = Path.Combine(workingRoot, Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(workingDirectory);

            var name = Path.GetFileName(databaseFile);

            try
            {
                // Journal or log right after the database: as consistent as possible
                foreach (var suffix in new[] { string.Empty }.Concat(CompanionSuffixes))
                {
                    var source = databaseFile + suffix;

                    if (suffix.Length > 0 && !File.Exists(source))
                    {
                        continue;
                    }

                    CopyFile(source, Path.Combine(workingDirectory, name + suffix));
                }
            }
            catch
            {
                Delete(workingDirectory);
                throw;
            }

            return new CyDataCollectorBrowserHistoryDatabase(workingDirectory, Path.Combine(workingDirectory, name));
        }

        /// <summary>
        /// Deletes the working copy, SQLite must be closed.
        /// </summary>
        public void Dispose()
        {
            Delete(_workingDirectory);
        }

        private static void CopyFile(string source, string workingPath)
        {
            using var input = CyFileForensic.OpenRead(source);
            using var working = new FileStream(workingPath, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[1024 * 1024];
            var cancellation = CyCancellation.Token;
            int read;

            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                working.Write(buffer, 0, read);
            }
        }

        private static void Delete(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Deletion of working copy \"{directory}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }
    }
}
