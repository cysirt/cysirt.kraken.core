using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Logon": Run keys, Winlogon shell and user init, Active Setup, group policy scripts, startup folders.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartLogon : CyDataCollectorAutoStartCategory
    {
        private const string CurrentVersion = @"Software\Microsoft\Windows\CurrentVersion";
        private const string CurrentVersionNt = @"Software\Microsoft\Windows NT\CurrentVersion";
        private const string TerminalServerInstall = CurrentVersionNt + @"\Terminal Server\Install\" + CurrentVersion;
        private const string StartupFolderApproved = "StartupFolder";

        public override string Name => "Logon";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            CollectMachine(context);

            foreach (var user in context.Users)
            {
                CollectUser(context, user);
            }
        }

        private void CollectMachine(CyDataCollectorAutoStartContext context)
        {
            var hive = context.Machine;

            CollectRunKeys(context, hive, null);

            foreach (var (path, wow64) in WithWow64(context, CurrentVersion + @"\Policies\Explorer\Run"))
            {
                CollectValues(context, hive, null, path, CyDataCollectorAutoStartValueKind.Command, wow64: wow64);
            }

            CollectValues(context, hive, null, CurrentVersionNt + @"\Winlogon", CyDataCollectorAutoStartValueKind.CommandList, ["Userinit", "Shell"]);
            CollectValues(context, hive, null, CurrentVersionNt + @"\Winlogon", CyDataCollectorAutoStartValueKind.Command, ["TaskMan", "VmApplet", "AppSetup"]);
            CollectValues(context, hive, null, CurrentVersionNt + @"\Winlogon\AlternateShells\AvailableShells", CyDataCollectorAutoStartValueKind.Command);
            CollectValues(context, hive, null, CurrentVersion + @"\Policies\System", CyDataCollectorAutoStartValueKind.Command, ["Shell"]);
            CollectValues(context, hive, null, @"SYSTEM\CurrentControlSet\Control\SafeBoot", CyDataCollectorAutoStartValueKind.Command, ["AlternateShell"]);
            CollectValues(context, hive, null, @"SYSTEM\CurrentControlSet\Control\Terminal Server\Wds\rdpwd", CyDataCollectorAutoStartValueKind.CommandList, ["StartupPrograms"]);
            CollectValues(context, hive, null, @"SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", CyDataCollectorAutoStartValueKind.Command, ["InitialProgram"]);
            CollectValues(context, hive, null, CurrentVersionNt + @"\Windows", CyDataCollectorAutoStartValueKind.Module, ["IconServiceLib"]);
            CollectValues(context, hive, null, @"Software\Microsoft\ServerCore\Shell Launcher", CyDataCollectorAutoStartValueKind.Command, ["Shell"]);

            foreach (var (path, wow64) in WithWow64(context, @"Software\Microsoft\Active Setup\Installed Components"))
            {
                CollectActiveSetup(context, hive, path, wow64);
            }

            foreach (var name in new[] { "AutoStartOnConnect", "AutoStartOnDisconnect" })
            {
                foreach (var (path, wow64) in WithWow64(context, $@"Software\Microsoft\Windows CE Services\{name}"))
                {
                    CollectValues(context, hive, null, path, CyDataCollectorAutoStartValueKind.Command, wow64: wow64);
                }
            }

            CollectScripts(context, hive, null, @"Software\Policies\Microsoft\Windows\System\Scripts", ["Startup", "Shutdown", "Logon", "Logoff"]);
            CollectScripts(context, hive, null, CurrentVersion + @"\Group Policy\Scripts", ["Startup", "Shutdown"]);

            using var shellFolders = hive.Open(CurrentVersion + @"\Explorer\Shell Folders");

            var commonStartup = shellFolders?.GetValue("Common Startup") as string ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

            CollectStartupFolder(context, hive, null, commonStartup);

            if (shellFolders?.GetValue("Common AltStartup") is string commonAltStartup)
            {
                CollectStartupFolder(context, hive, null, commonAltStartup);
            }
        }

        private void CollectUser(CyDataCollectorAutoStartContext context, CyUserProfile user)
        {
            var hive = user.Hive;

            if (hive != null)
            {
                CollectRunKeys(context, hive, user);

                foreach (var (path, wow64) in WithWow64(context, CurrentVersion + @"\Policies\Explorer\Run"))
                {
                    CollectValues(context, hive, user, path, CyDataCollectorAutoStartValueKind.Command, wow64: wow64);
                }

                CollectValues(context, hive, user, CurrentVersionNt + @"\Windows", CyDataCollectorAutoStartValueKind.Command, ["Load", "Run"]);
                CollectValues(context, hive, user, CurrentVersionNt + @"\Winlogon", CyDataCollectorAutoStartValueKind.CommandList, ["Shell"]);
                CollectValues(context, hive, user, CurrentVersion + @"\Policies\System", CyDataCollectorAutoStartValueKind.Command, ["Shell"]);
                CollectValues(context, hive, user, "Environment", CyDataCollectorAutoStartValueKind.Command, ["UserInitMprLogonScript"]);

                CollectScripts(context, hive, user, CurrentVersion + @"\Group Policy\Scripts", ["Logon", "Logoff"]);
                CollectScripts(context, hive, user, @"Software\Policies\Microsoft\Windows\System\Scripts", ["Logon", "Logoff"]);
            }

            // Startup folders: configured in the user's hive, default below the profile
            using var userShellFolders = hive?.Open(CurrentVersion + @"\Explorer\User Shell Folders");

            var startup = ExpandUserPath(userShellFolders?.GetValue("Startup") as string, user)
                ?? (user.ProfilePath != null ? Path.Combine(user.ProfilePath, @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup") : null);

            if (startup != null)
            {
                CollectStartupFolder(context, hive, user, startup);
            }

            if (ExpandUserPath(userShellFolders?.GetValue("AltStartup") as string, user) is { } altStartup)
            {
                CollectStartupFolder(context, hive, user, altStartup);
            }
        }

        // Also the 32 bit views and terminal server install variants
        private void CollectRunKeys(CyDataCollectorAutoStartContext context, CyRegistryHive hive, CyUserProfile? user)
        {
            CollectValues(context, hive, user, CurrentVersion + @"\Run", CyDataCollectorAutoStartValueKind.Command, startupApproved: "Run");

            if (context.Is64BitOperatingSystem)
            {
                CollectValues(context, hive, user, @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Run", CyDataCollectorAutoStartValueKind.Command, startupApproved: "Run32", wow64: true);
            }

            foreach (var name in new[] { "RunOnce", "RunServices", "RunServicesOnce" })
            {
                foreach (var (path, wow64) in WithWow64(context, $@"{CurrentVersion}\{name}"))
                {
                    CollectValues(context, hive, user, path, CyDataCollectorAutoStartValueKind.Command, wow64: wow64);
                }
            }

            foreach (var (path, wow64) in WithWow64(context, CurrentVersion + @"\RunOnceEx"))
            {
                CollectRunOnceEx(context, hive, user, path, wow64);
            }

            foreach (var name in new[] { "Run", "RunOnce" })
            {
                CollectValues(context, hive, user, $@"{TerminalServerInstall}\{name}", CyDataCollectorAutoStartValueKind.Command);
            }

            CollectRunOnceEx(context, hive, user, TerminalServerInstall + @"\RunOnceEx", false);
        }

        // Run once per user at logon; shell components name their module in "ShellComponent", "StubPath" is a parameter then
        private void CollectActiveSetup(CyDataCollectorAutoStartContext context, CyRegistryHive hive, string path, bool wow64)
        {
            using var key = hive.Open(path);

            foreach (var componentId in key?.GetSubKeyNames() ?? [])
            {
                using var component = key!.OpenSubKey(componentId);

                var stubPath = component?.GetValue("StubPath") as string;

                if (component == null || string.IsNullOrWhiteSpace(stubPath))
                {
                    continue;
                }

                var name = component.GetValue(null) as string;
                var shellComponent = component.GetValue("ShellComponent") as string;
                var enabled = component.GetValue("IsInstalled") is not int isInstalled || isInstalled != 0;

                var launchString = string.IsNullOrWhiteSpace(shellComponent) ? stubPath : shellComponent;
                var imagePath = string.IsNullOrWhiteSpace(shellComponent) ? CyExecutablePath.FromLaunchString(stubPath) : CyExecutablePath.FromModuleName(shellComponent);

                context.Add(Name, key.Path, string.IsNullOrWhiteSpace(name) ? componentId : name, launchString, wow64 ? context.ToWow64(imagePath) : imagePath, enabled, component.LastWriteTime);
            }
        }

        // Numbered subkeys with values "command" or "module.dll|Function"
        private void CollectRunOnceEx(CyDataCollectorAutoStartContext context, CyRegistryHive hive, CyUserProfile? user, string path, bool wow64)
        {
            using var key = hive.Open(path);

            if (key == null)
            {
                return;
            }

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(subKeyName);

                if (subKey == null)
                {
                    continue;
                }

                foreach (var valueName in subKey.GetValueNames())
                {
                    if (subKey.GetValue(valueName) is not string launchString || launchString.Trim().Length == 0)
                    {
                        continue;
                    }

                    var pipe = launchString.IndexOf('|');
                    var imagePath = pipe > 0 ? CyExecutablePath.FromModuleName(launchString[..pipe], user?.Variables) : CyExecutablePath.FromLaunchString(launchString, user?.Variables);

                    context.Add(Name, subKey.Path, valueName.Length > 0 ? valueName : subKeyName, launchString, wow64 ? context.ToWow64(imagePath) : imagePath, true, subKey.LastWriteTime, user);
                }
            }
        }

        // Scripts\<type>\<policy>\<script> with the values "Script" and "Parameters"
        private void CollectScripts(CyDataCollectorAutoStartContext context, CyRegistryHive hive, CyUserProfile? user, string scriptsPath, string[] types)
        {
            foreach (var type in types)
            {
                using var typeKey = hive.Open($@"{scriptsPath}\{type}");

                if (typeKey == null)
                {
                    continue;
                }

                foreach (var policyName in typeKey.GetSubKeyNames())
                {
                    using var policyKey = typeKey.OpenSubKey(policyName);

                    foreach (var scriptName in policyKey?.GetSubKeyNames() ?? [])
                    {
                        using var scriptKey = policyKey!.OpenSubKey(scriptName);

                        if (scriptKey?.GetValue("Script") is not string script || script.Trim().Length == 0)
                        {
                            continue;
                        }

                        var parameters = scriptKey.GetValue("Parameters") as string;
                        var launchString = string.IsNullOrWhiteSpace(parameters) ? script : $"{script} {parameters}";

                        context.Add(Name, scriptKey.Path, script, launchString, CyExecutablePath.FromCommandLine(script.Contains(' ') && !script.StartsWith('"') ? $"\"{script}\"" : script, user?.Variables), true, scriptKey.LastWriteTime, user);
                    }
                }
            }
        }

        // Every file except desktop.ini, shell links resolved to their target
        private void CollectStartupFolder(CyDataCollectorAutoStartContext context, CyRegistryHive? hive, CyUserProfile? user, string folder)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    return;
                }

                foreach (var fileName in Directory.EnumerateFiles(folder))
                {
                    var name = Path.GetFileName(fileName);

                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var imagePath = fileName;

                    try
                    {
                        if (CyLnkResolver.IsShellLink(fileName) && CyLnkResolver.GetTargetPath(fileName, user?.Variables) is { } targetPath)
                        {
                            imagePath = targetPath;
                        }
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        CyLog.Warning($"Resolving shell link \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                    }

                    var enabled = hive == null || IsStartupApproved(hive, StartupFolderApproved, name);

                    // The link is the source, a file placed in the folder itself is the image
                    context.Add(Name, folder, name, fileName, imagePath, enabled, File.GetLastWriteTimeUtc(fileName), user, imagePath != fileName ? fileName : null);
                }
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                CyLog.Information($"Startup folder \"{folder}\" not accessible (reason: \"{e.ToMessage()}\")");
            }
        }

        // Variables of a user hive refer to that user's profile
        private static string? ExpandUserPath(string? path, CyUserProfile user)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            return CyExecutablePath.ExpandEnvironmentVariables(path, user.Variables);
        }
    }
}
