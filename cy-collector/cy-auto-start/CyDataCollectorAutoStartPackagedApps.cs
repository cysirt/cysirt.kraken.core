using System.Xml.Linq;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Packaged Apps": startup tasks of Store/MSIX apps, per user.
    /// </summary>
    /// <remarks>
    /// The task state is in the user's classes hive, the executable in the StartupTask extension of the package manifest.
    /// </remarks>
    internal sealed class CyDataCollectorAutoStartPackagedApps : CyDataCollectorAutoStartCategory
    {
        private const string AppModel = @"Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel";
        private const string ResourcePrefix = "ms-resource:";

        // StartupTaskState: Disabled, DisabledByUser, Enabled, DisabledByPolicy, EnabledByPolicy
        private const int StateEnabled = 2;
        private const int StateEnabledByPolicy = 4;

        public override string Name => "Packaged Apps";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var user in context.Users)
            {
                using var systemAppData = user.ClassesHive?.Open($@"{AppModel}\SystemAppData");

                if (systemAppData == null)
                {
                    continue;
                }

                var packages = GetPackages(user.ClassesHive!);

                foreach (var family in systemAppData.GetSubKeyNames())
                {
                    using var familyKey = systemAppData.OpenSubKey(family);

                    foreach (var taskId in familyKey?.GetSubKeyNames() ?? [])
                    {
                        using var taskKey = familyKey!.OpenSubKey(taskId);

                        if (taskKey?.GetValue("State") is not int state)
                        {
                            continue;
                        }

                        var familyPackages = packages.Where(package => package.Family.Equals(family, StringComparison.OrdinalIgnoreCase)).ToList();

                        // Without an executable in the manifest, the package folder is the image (like Autoruns)
                        string? imagePath = familyPackages.Count > 0 ? familyPackages[0].RootFolder : null;
                        var displayName = familyPackages.Select(package => Readable(package.DisplayName)).FirstOrDefault(name => name != null);

                        foreach (var package in familyPackages)
                        {
                            if (FindStartupTask(package.RootFolder, taskId) is ({ } executable, var taskDisplayName))
                            {
                                imagePath = Path.Combine(package.RootFolder, executable);
                                displayName = Readable(package.DisplayName) ?? Readable(taskDisplayName) ?? displayName;
                                break;
                            }
                        }

                        context.Add(Name, systemAppData.Path, displayName ?? taskId, taskKey.Path, imagePath, state is StateEnabled or StateEnabledByPolicy, taskKey.LastWriteTime, user);
                    }
                }
            }
        }

        private static List<(string Family, string RootFolder, string? DisplayName)> GetPackages(CyRegistryHive classesHive)
        {
            var packages = new List<(string Family, string RootFolder, string? DisplayName)>();

            using var packagesKey = classesHive.Open($@"{AppModel}\Repository\Packages");

            foreach (var fullName in packagesKey?.GetSubKeyNames() ?? [])
            {
                using var packageKey = packagesKey!.OpenSubKey(fullName);

                if (packageKey?.GetValue("PackageRootFolder") is not string rootFolder)
                {
                    continue;
                }

                // Full name "Name_Version_Architecture_ResourceId_PublisherId", family name "Name_PublisherId"
                var parts = fullName.Split('_');
                var family = parts.Length >= 2 ? $"{parts[0]}_{parts[^1]}" : fullName;

                packages.Add((family, rootFolder, packageKey.GetValue("DisplayName") as string));
            }

            return packages;
        }

        // Executable of the extension or the application
        private static (string? Executable, string? DisplayName) FindStartupTask(string rootFolder, string taskId)
        {
            var manifestFile = Path.Combine(rootFolder, "AppxManifest.xml");

            try
            {
                if (!File.Exists(manifestFile))
                {
                    return (null, null);
                }

                using var file = CyFileForensic.OpenRead(manifestFile);

                var startupTask = XDocument.Load(file).Descendants()
                    .FirstOrDefault(element => element.Name.LocalName == "StartupTask" && string.Equals((string?)element.Attribute("TaskId"), taskId, StringComparison.OrdinalIgnoreCase));

                if (startupTask == null)
                {
                    return (null, null);
                }

                var executable = startupTask.AncestorsAndSelf()
                    .Select(element => (string?)element.Attribute("Executable"))
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

                return (executable, (string?)startupTask.Attribute("DisplayName"));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Debug($"Reading package manifest \"{manifestFile}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return (null, null);
        }

        // Resource references ("ms-resource:...") are only resolvable through the package resources
        private static string? Readable(string? displayName) =>
            string.IsNullOrWhiteSpace(displayName) || displayName.StartsWith(ResourcePrefix, StringComparison.OrdinalIgnoreCase) ? null : displayName;
    }
}
