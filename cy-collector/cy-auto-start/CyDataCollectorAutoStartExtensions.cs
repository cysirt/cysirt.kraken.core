using System.ServiceProcess;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// "Time Providers": DLLs loaded by the Windows Time service. Not in Autoruns, like the other categories of this file.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartTimeProviders : CyDataCollectorAutoStartCategory
    {
        public override string Name => "Time Providers";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            using var key = context.Machine.Open(@"SYSTEM\CurrentControlSet\Services\W32Time\TimeProviders");

            foreach (var name in key?.GetSubKeyNames() ?? [])
            {
                using var provider = key!.OpenSubKey(name);

                if (provider?.GetValue("DllName") is string { Length: > 0 } dll)
                {
                    context.Add(Name, provider.Path, name, dll, CyExecutablePath.FromModuleName(dll), provider.GetValue("Enabled") is not 0, provider.LastWriteTime);
                }
            }
        }
    }

    /// <summary>
    /// "Netsh Helpers": DLLs loaded by every start of netsh.exe.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartNetshHelpers : CyDataCollectorAutoStartCategory
    {
        public override string Name => "Netsh Helpers";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\NetSh"))
            {
                CollectValues(context, context.Machine, null, path, CyDataCollectorAutoStartValueKind.Module, wow64: wow64);
            }
        }
    }

    /// <summary>
    /// "PowerShell Profiles": scripts run by every start of PowerShell, of all users and of each user.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartPowerShellProfiles : CyDataCollectorAutoStartCategory
    {
        public override string Name => "PowerShell Profiles";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            CollectFolder(context, Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0"), null);

            if (context.Is64BitOperatingSystem)
            {
                CollectFolder(context, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), @"WindowsPowerShell\v1.0"), null);
            }

            // One folder per version, e.g. "7"
            var powerShell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell");

            if (Directory.Exists(powerShell))
            {
                foreach (var folder in Directory.EnumerateDirectories(powerShell))
                {
                    CollectFolder(context, folder, null);
                }
            }

            foreach (var user in context.Users)
            {
                using var shellFolders = user.Hive?.Open(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");

                // Often redirected, e.g. to OneDrive
                var documents = shellFolders?.GetValue("Personal") is string { Length: > 0 } personal
                    ? CyExecutablePath.ExpandEnvironmentVariables(personal, user.Variables)
                    : user.ProfilePath != null ? Path.Combine(user.ProfilePath, "Documents") : null;

                if (documents == null || CyFileForensic.IsNetworkPath(documents))
                {
                    continue;
                }

                CollectFolder(context, Path.Combine(documents, "WindowsPowerShell"), user);
                CollectFolder(context, Path.Combine(documents, "PowerShell"), user);
            }
        }

        // "profile.ps1" of all hosts, e.g. "Microsoft.PowerShell_profile.ps1" of one host
        private void CollectFolder(CyDataCollectorAutoStartContext context, string folder, CyUserProfile? user)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    return;
                }

                foreach (var fileName in Directory.EnumerateFiles(folder, "*profile.ps1"))
                {
                    context.Add(Name, folder, Path.GetFileName(fileName), fileName, fileName, true, File.GetLastWriteTimeUtc(fileName), user);
                }
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                CyLog.Information($"PowerShell profiles in \"{folder}\" not accessible (reason: \"{e.ToMessage()}\")");
            }
        }
    }

    /// <summary>
    /// "BITS Jobs": transfer jobs that start a program when they complete or fail.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartBitsJobs : CyDataCollectorAutoStartCategory
    {
        private const string ServiceName = "BITS";

        public override string Name => "BITS Jobs";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            // Reading the jobs would start the service and change the system; it runs while it has jobs
            using (var service = new ServiceController(ServiceName))
            {
                if (service.Status != ServiceControllerStatus.Running)
                {
                    CyLog.Information("BITS jobs not collected, the service is not running");
                    return;
                }
            }

            var jobs = CyBitsJobs.Read(allUsers: CyPrivileges.IsAdministrator());

            CyLog.Debug($"BITS jobs: {jobs.Count}, with command line: {jobs.Count(job => job.CommandLine != null)}");

            foreach (var job in jobs.Where(job => job.CommandLine != null))
            {
                var user = context.FindUser(job.Owner);

                context.Add(Name, "BITS", job.Name, job.CommandLine, CyExecutablePath.FromLaunchString(job.CommandLine, user?.Variables), true, job.Created, user);
            }
        }
    }
}
