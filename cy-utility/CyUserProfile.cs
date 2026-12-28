using System.Security;
using System.Security.Principal;
using Microsoft.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// A user profile of the machine with its registry hives, live if the user is logged on, otherwise offline.
    /// </summary>
    internal sealed class CyUserProfile : IDisposable
    {
        private const string ProfileListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

        // ERROR_ACCESS_DENIED of CyFileForensic.OpenRead
        private const int AccessDenied = 5;

        public required string Sid { get; init; }

        /// <summary>DOMAIN\User, the SID if it cannot be translated.</summary>
        public required string Name { get; init; }

        public string? ProfilePath { get; init; }

        /// <summary>
        /// The user's environment that paths in the user's hives refer to, e.g. %APPDATA%; null if the profile is unknown.
        /// </summary>
        public IReadOnlyDictionary<string, string>? Variables { get; init; }

        /// <summary>NTUSER.DAT, null if not accessible.</summary>
        public CyRegistryHive? Hive { get; init; }

        /// <summary>UsrClass.dat, null if not accessible or not opened.</summary>
        public CyRegistryHive? ClassesHive { get; init; }

        public void Dispose()
        {
            Hive?.Dispose();
            ClassesHive?.Dispose();
        }

        /// <summary>
        /// Opens all user profiles of the machine, to be disposed by the caller.
        /// </summary>
        /// <param name="purpose">For log entries, e.g. "Auto-start entries".</param>
        public static List<CyUserProfile> OpenAll(CyRegistryHive machine, string purpose, bool openClassesHive)
        {
            var users = new List<CyUserProfile>();

            using var profileList = machine.Open(ProfileListKey);

            if (profileList == null)
            {
                return users;
            }

            using var usersRoot = RegistryKey.OpenBaseKey(RegistryHive.Users, RegistryView.Default);

            foreach (var sid in profileList.GetSubKeyNames())
            {
                // Backup entries and other non user profiles
                if (!sid.StartsWith("S-1-5-", StringComparison.Ordinal) || sid.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using var profileKey = profileList.OpenSubKey(sid);

                var profilePath = profileKey?.GetValue("ProfileImagePath") is string path ? Environment.ExpandEnvironmentVariables(path) : null;
                var name = TranslateSid(sid);
                var hive = OpenHive(usersRoot, sid, $@"HKU\{sid}", profilePath != null ? Path.Combine(profilePath, "NTUSER.DAT") : null, name, purpose);

                users.Add(new CyUserProfile
                {
                    Sid = sid,
                    Name = name,
                    ProfilePath = profilePath,
                    Variables = profilePath != null ? ReadVariables(name, profilePath, hive) : null,
                    Hive = hive,
                    ClassesHive = openClassesHive
                        ? OpenHive(usersRoot, sid + "_Classes", $@"HKU\{sid}_Classes", profilePath != null ? Path.Combine(profilePath, @"AppData\Local\Microsoft\Windows\UsrClass.dat") : null, name, purpose)
                        : null
                });
            }

            return users;
        }

        // Profile folders (also redirected), "Environment" and, if logged on, "Volatile Environment"
        private static Dictionary<string, string> ReadVariables(string name, string profilePath, CyRegistryHive? hive)
        {
            var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["USERNAME"] = name[(name.IndexOf('\\') + 1)..],
                ["USERPROFILE"] = profilePath,
                ["APPDATA"] = Path.Combine(profilePath, @"AppData\Roaming"),
                ["LOCALAPPDATA"] = Path.Combine(profilePath, @"AppData\Local"),
                ["TEMP"] = Path.Combine(profilePath, @"AppData\Local\Temp"),
                ["TMP"] = Path.Combine(profilePath, @"AppData\Local\Temp")
            };

            if (Path.GetPathRoot(profilePath) is { Length: > 0 } root)
            {
                variables["HOMEDRIVE"] = root.TrimEnd('\\');
                variables["HOMEPATH"] = profilePath[variables["HOMEDRIVE"].Length..];
            }

            if (hive == null)
            {
                return variables;
            }

            try
            {
                // E.g. "\\server\profiles\user\AppData\Roaming"
                using (var shellFolders = hive.Open(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                {
                    foreach (var (valueName, variable) in new[] { ("AppData", "APPDATA"), ("Local AppData", "LOCALAPPDATA") })
                    {
                        if (shellFolders?.GetValue(valueName) is string folder && folder.Trim().Length > 0)
                        {
                            variables[variable] = CyExecutablePath.ExpandEnvironmentVariables(folder.Trim(), variables);
                        }
                    }
                }

                foreach (var keyPath in new[] { "Environment", "Volatile Environment" })
                {
                    using var key = hive.Open(keyPath);

                    foreach (var valueName in key?.GetValueNames() ?? [])
                    {
                        if (valueName.Length > 0 && key!.GetValue(valueName) is string value)
                        {
                            variables[valueName] = CyExecutablePath.ExpandEnvironmentVariables(value, variables);
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The defaults below the profile are used
                CyLog.Debug($"Reading environment variables of user \"{name}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return variables;
        }

        private static CyRegistryHive? OpenHive(RegistryKey usersRoot, string keyName, string displayName, string? hiveFile, string userName, string purpose)
        {
            try
            {
                var liveKey = usersRoot.OpenSubKey(keyName, false);

                if (liveKey != null)
                {
                    return CyRegistryHive.Live(displayName, liveKey);
                }
            }
            catch (Exception e) when (e is SecurityException or UnauthorizedAccessException)
            {
                // Loaded but not accessible: the file is locked as well
                CyLog.Information($"{purpose} of user \"{userName}\" in \"{displayName}\" not accessible, administrative permissions required");

                return null;
            }

            if (hiveFile == null || !File.Exists(hiveFile))
            {
                return null;
            }

            try
            {
                return CyRegistryHive.Offline(displayName, hiveFile);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or SecurityException || (e is IOException { HResult: AccessDenied }))
            {
                CyLog.Information($"{purpose} of user \"{userName}\" in \"{hiveFile}\" not accessible, administrative permissions required");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Reading registry hive \"{hiveFile}\" of user \"{userName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static string TranslateSid(string sid)
        {
            try
            {
                return new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return sid;
            }
        }
    }
}
