using System.Xml.Linq;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Scheduled Tasks": programs and COM handlers started by scheduled tasks.
    /// </summary>
    /// <remarks>
    /// From the task files if accessible, which also finds tasks hidden from the task scheduler API; otherwise through WMI.
    /// </remarks>
    internal sealed class CyDataCollectorAutoStartScheduledTasks : CyDataCollectorAutoStartCategory
    {
        private const string Location = "Task Scheduler";
        private const string TaskSchedulerNamespace = @"root\Microsoft\Windows\TaskScheduler";

        // MSFT_ScheduledTask.State: Unknown, Disabled, Queued, Ready, Running
        private const int StateDisabled = 1;

        public override string Name => "Scheduled Tasks";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            var tasksDirectory = Path.Combine(Environment.SystemDirectory, "Tasks");

            List<string> taskFiles = [];

            try
            {
                taskFiles = [.. Directory.EnumerateFiles(tasksDirectory, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 })];
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                CyLog.Debug($"Scheduled task files in \"{tasksDirectory}\" not accessible (reason: \"{e.ToMessage()}\")");
            }

            if (taskFiles.Count == 0)
            {
                CyLog.Information($"Scheduled task files in \"{tasksDirectory}\" not accessible, collecting the tasks visible to the user through WMI");

                CollectFromWmi(context);

                return;
            }

            foreach (var taskFile in taskFiles)
            {
                CyCancellation.ThrowIfRequested();

                try
                {
                    CollectFromFile(context, taskFile, taskFile[tasksDirectory.Length..]);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Reading scheduled task \"{taskFile}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
        }

        private void CollectFromFile(CyDataCollectorAutoStartContext context, string taskFile, string taskPath)
        {
            XElement? root;

            using (var file = CyFileForensic.OpenRead(taskFile))
            {
                root = XDocument.Load(file).Root;
            }
            var ns = root?.Name.Namespace ?? XNamespace.None;
            var actions = root?.Element(ns + "Actions");

            if (actions == null)
            {
                return;
            }

            var enabled = !string.Equals(root!.Element(ns + "Settings")?.Element(ns + "Enabled")?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            var timestamp = File.GetLastWriteTimeUtc(taskFile);

            // Paths refer to the environment of the account the task runs as
            var principal = context.FindUser(root.Element(ns + "Principals")?.Element(ns + "Principal")?.Element(ns + "UserId")?.Value);

            foreach (var exec in actions.Elements(ns + "Exec"))
            {
                AddExec(context, taskPath, exec.Element(ns + "Command")?.Value, exec.Element(ns + "Arguments")?.Value, enabled, timestamp, principal?.Variables, taskFile);
            }

            foreach (var comHandler in actions.Elements(ns + "ComHandler"))
            {
                AddComHandler(context, taskPath, comHandler.Element(ns + "ClassId")?.Value, enabled, timestamp, taskFile);
            }
        }

        private void CollectFromWmi(CyDataCollectorAutoStartContext context)
        {
            try
            {
                using var connection = new CyWmiConnection($@"\\.\{TaskSchedulerNamespace}");

                foreach (var task in connection.CreateQuery("SELECT TaskName, TaskPath, State, Actions FROM MSFT_ScheduledTask", CyCancellation.Token))
                {
                    using var _ = task;

                    var taskPath = $"{task["TaskPath"]}{task["TaskName"]}";
                    var enabled = task["State"] is not { } state || Convert.ToInt32(state) != StateDisabled;

                    if (task["Actions"] is not CyWmiObject[] actions)
                    {
                        continue;
                    }

                    foreach (var action in actions)
                    {
                        using var __ = action;

                        // Reading properties of another class fails
                        switch (action.Class)
                        {
                            case "MSFT_TaskExecAction":
                                AddExec(context, taskPath, action["Execute"] as string, action["Arguments"] as string, enabled, null, null, null);
                                break;

                            case "MSFT_TaskComHandlerAction":
                                AddComHandler(context, taskPath, action["ClassId"] as string, enabled, null, null);
                                break;
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Information($"Scheduled tasks in \"{TaskSchedulerNamespace}\" not accessible (reason: \"{e.ToMessage()}\")");
            }
        }

        private void AddExec(CyDataCollectorAutoStartContext context, string taskPath, string? command, string? arguments, bool enabled, DateTimeOffset? timestamp, IReadOnlyDictionary<string, string>? variables, string? taskFile)
        {
            command = command?.Trim();
            arguments = arguments?.Trim();

            if (string.IsNullOrEmpty(command))
            {
                return;
            }

            var launchString = string.IsNullOrEmpty(arguments) ? command : $"{command} {arguments}";

            // The command is a path on its own, may contain spaces without quotes
            var quotedCommand = command.StartsWith('"') || !command.Contains(' ') ? command : $"\"{command}\"";

            context.Add(Name, Location, taskPath, launchString, CyExecutablePath.FromLaunchString($"{quotedCommand} {arguments}".Trim(), variables), enabled, timestamp, sourcePath: taskFile);
        }

        private void AddComHandler(CyDataCollectorAutoStartContext context, string taskPath, string? classId, bool enabled, DateTimeOffset? timestamp, string? taskFile)
        {
            classId = classId?.Trim();

            if (string.IsNullOrEmpty(classId))
            {
                return;
            }

            // Not registered: skipped like in Autoruns, nothing would be loaded
            if (context.ResolveClsid(classId) is ({ } launchString, var imagePath))
            {
                context.Add(Name, Location, taskPath, launchString, imagePath, enabled, timestamp, sourcePath: taskFile);
            }
        }
    }
}
