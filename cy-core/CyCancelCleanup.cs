using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Removes what a cancelled collection leaves besides its output, which the core removes itself: the log file of the
    /// run and the output directory, if the run created it.
    /// </summary>
    public sealed class CyCancelCleanup
    {
        private readonly string? _outputDirectory;
        private readonly bool _outputDirectoryExisted;
        private readonly string? _logFile;

        // -1 if the log file did not exist
        private readonly long _logFileLength;

        private CyCancelCleanup(string? outputDirectory, string? logFile)
        {
            _outputDirectory = outputDirectory;
            _outputDirectoryExisted = outputDirectory != null && Directory.Exists(outputDirectory);
            _logFile = logFile;
            _logFileLength = logFile != null && File.Exists(logFile) ? new FileInfo(logFile).Length : -1;
        }

        /// <summary>
        /// Records the state before the run, before the log file is opened.
        /// </summary>
        public static CyCancelCleanup Capture(string? outputDirectory, string? logFile) =>
            new(outputDirectory != null ? Path.GetFullPath(outputDirectory) : null, logFile != null ? Path.GetFullPath(logFile) : null);

        /// <summary>
        /// Deletes the log file or cuts it to its length before the run (entries are appended), then removes the output
        /// directory if the run created it and it is empty. The log file must be closed.
        /// </summary>
        public void Run()
        {
            try
            {
                if (_logFile != null && File.Exists(_logFile))
                {
                    if (_logFileLength < 0)
                    {
                        File.Delete(_logFile);
                    }
                    else
                    {
                        using var stream = new FileStream(_logFile, FileMode.Open, FileAccess.Write, FileShare.None);

                        stream.SetLength(Math.Min(_logFileLength, stream.Length));
                    }
                }

                if (_outputDirectory != null && !_outputDirectoryExisted && Directory.Exists(_outputDirectory) &&
                    !Directory.EnumerateFileSystemEntries(_outputDirectory).Any())
                {
                    Directory.Delete(_outputDirectory);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                CyLog.Warning($"Removal of the log file \"{_logFile}\" or the output directory \"{_outputDirectory}\" failed (reason: \"{e.ToMessage()}\")");
            }
        }
    }
}
