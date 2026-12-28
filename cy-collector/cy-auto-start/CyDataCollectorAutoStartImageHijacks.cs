namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Image Hijacks": debuggers and monitors attached to programs (IFEO, SilentProcessExit),
    /// command processor auto-run and changed open commands of executable file types.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartImageHijacks : CyDataCollectorAutoStartCategory
    {
        private const string ImageFileExecutionOptions = @"Software\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";

        // Their open command runs every file of that type (as checked by Autoruns)
        private static readonly string[] FileClasses = ["exefile", "comfile", "batfile", "cmdfile", "piffile", "scrfile", "htmlfile"];

        public override string Name => "Image Hijacks";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var machine = context.Machine;

            foreach (var (path, wow64) in WithWow64(context, ImageFileExecutionOptions))
            {
                CollectSubKeyValues(context, machine, null, path, "Debugger", CyDataCollectorAutoStartValueKind.Command, wow64);
            }

            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\Windows NT\CurrentVersion\SilentProcessExit"))
            {
                CollectSubKeyValues(context, machine, null, path, "MonitorProcess", CyDataCollectorAutoStartValueKind.Command, wow64);
            }

            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\Command Processor"))
            {
                CollectValues(context, machine, null, path, CyDataCollectorAutoStartValueKind.Command, ["AutoRun"], wow64: wow64);
            }

            foreach (var fileClass in FileClasses)
            {
                CollectOpenCommand(context, machine, null, $@"Software\Classes\{fileClass}\shell\open\command");
            }

            foreach (var user in context.Users)
            {
                CollectValues(context, user.Hive, user, @"Software\Microsoft\Command Processor", CyDataCollectorAutoStartValueKind.Command, ["AutoRun"]);

                foreach (var fileClass in FileClasses)
                {
                    CollectOpenCommand(context, user.ClassesHive, user, $@"{fileClass}\shell\open\command");
                }
            }
        }

        /// <summary>
        /// Open command of a file class; the standard "%1" (run the file itself) is not a hijack.
        /// </summary>
        private void CollectOpenCommand(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string path)
        {
            using var key = hive?.Open(path);

            if (key?.GetValue(null) is not string command || command.Trim().Length == 0)
            {
                return;
            }

            var trimmedCommand = command.Trim();

            if (trimmedCommand.StartsWith("\"%1\"", StringComparison.Ordinal) || trimmedCommand.StartsWith("%1", StringComparison.Ordinal))
            {
                return;
            }

            context.Add(Name, key.Path, "(Default)", command, CyExecutablePath.FromLaunchString(command, user?.Variables), true, key.LastWriteTime, user);
        }
    }
}
