using System.Text.RegularExpressions;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Resolves the executable a command line starts, the way Windows does.
    /// </summary>
    /// <remarks>
    /// Paths from a user's registry hive refer to that user's environment (e.g. %APPDATA%): pass the user's variables.
    /// </remarks>
    internal static partial class CyExecutablePath
    {
        private const string NtObjectPrefix = @"\??\";
        private const string SystemRootPrefix = @"\SystemRoot\";
        private const string ExecutableExtension = ".exe";
        private const string DllExtension = ".dll";

        private static readonly string WindowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static readonly string SystemDirectory = Environment.SystemDirectory;

        /// <summary>
        /// Gets the executable of a command line; an unquoted path is resolved like Windows does for
        /// "C:\Program Files\App\app.exe -argument".
        /// </summary>
        /// <param name="variables">Variables of the user the command line belongs to, null for the collecting process.</param>
        /// <returns>The existing file, otherwise the most likely path; null for an empty command line.</returns>
        public static string? FromCommandLine(string? commandLine, IReadOnlyDictionary<string, string>? variables = null)
        {
            return Parse(commandLine, variables).Path;
        }

        /// <summary>
        /// Like <see cref="FromCommandLine"/>, but the hosted DLL for rundll32 and regsvr32 and the program of boot execute
        /// entries ("autocheck autochk *").
        /// </summary>
        public static string? FromLaunchString(string? launchString, IReadOnlyDictionary<string, string>? variables = null)
        {
            if (string.IsNullOrWhiteSpace(launchString))
            {
                return null;
            }

            const string autoCheckPrefix = "autocheck ";

            var trimmedLaunchString = launchString.Trim();

            if (trimmedLaunchString.StartsWith(autoCheckPrefix, StringComparison.OrdinalIgnoreCase))
            {
                trimmedLaunchString = trimmedLaunchString[autoCheckPrefix.Length..];
            }

            var (path, arguments) = Parse(trimmedLaunchString, variables);

            if (path != null && string.Equals(Path.GetFileName(path), "rundll32.exe", StringComparison.OrdinalIgnoreCase) && arguments.Length > 0)
            {
                // Switches before the DLL, e.g. "/d acproxy.dll,Entry"
                while (arguments.StartsWith('/') || arguments.StartsWith('-'))
                {
                    var space = arguments.IndexOf(' ');

                    arguments = space > 0 ? arguments[(space + 1)..].TrimStart() : string.Empty;
                }

                // "file.dll,Entry", "\"C:\Program Files\App\app.dll\",Entry" or "file.dll Entry"
                var dll = arguments.StartsWith('"')
                    ? arguments[1..].Split('"')[0]
                    : arguments.Split(',', ' ')[0];

                if (FromModuleName(dll, variables) is { } dllPath)
                {
                    return dllPath;
                }
            }

            if (path != null && string.Equals(Path.GetFileName(path), "regsvr32.exe", StringComparison.OrdinalIgnoreCase) && arguments.Length > 0)
            {
                // The last argument that is not a switch
                var dll = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault(argument => !argument.StartsWith('/') && !argument.StartsWith('-'));

                if (FromModuleName(dll, variables) is { } dllPath)
                {
                    return dllPath;
                }
            }

            return path;
        }

        /// <summary>
        /// Gets the path of a module name of a registry list (e.g. "msv1_0"): looked up in the system directories, ".dll"
        /// appended without extension.
        /// </summary>
        public static string? FromModuleName(string? moduleName, IReadOnlyDictionary<string, string>? variables = null)
        {
            if (string.IsNullOrWhiteSpace(moduleName))
            {
                return null;
            }

            var name = ExpandEnvironmentVariables(moduleName, variables).Trim().Trim('"');

            if (name.Length == 0)
            {
                return null;
            }

            if (!Path.HasExtension(name))
            {
                return FindExisting(name + DllExtension) ?? FindExisting(name) ?? GetFullPathCandidates(name + DllExtension).FirstOrDefault();
            }

            return FindExisting(name) ?? GetFullPathCandidates(name).FirstOrDefault();
        }

        /// <summary>
        /// Expands the given variables first, the others from the environment of the collecting process.
        /// </summary>
        public static string ExpandEnvironmentVariables(string text, IReadOnlyDictionary<string, string>? variables)
        {
            if (variables is { Count: > 0 })
            {
                text = RegExVariable().Replace(text, match => variables.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);
            }

            return Environment.ExpandEnvironmentVariables(text);
        }

        private static (string? Path, string Arguments) Parse(string? commandLine, IReadOnlyDictionary<string, string>? variables)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                return (null, string.Empty);
            }

            var expandedCommandLine = ExpandEnvironmentVariables(commandLine, variables).Trim();

            if (expandedCommandLine.StartsWith('"'))
            {
                var closingQuote = expandedCommandLine.IndexOf('"', 1);
                var quotedPath = closingQuote > 0 ? expandedCommandLine[1..closingQuote] : expandedCommandLine[1..];
                var quotedArguments = closingQuote > 0 ? expandedCommandLine[(closingQuote + 1)..].Trim() : string.Empty;

                return (FindExisting(quotedPath) ?? GetFullPathCandidates(quotedPath).FirstOrDefault(), quotedArguments);
            }

            // Space separated prefixes from the shortest to the longest
            var parts = expandedCommandLine.Split(' ');

            for (int count = 1; count <= parts.Length; count++)
            {
                var candidate = string.Join(' ', parts, 0, count);
                var arguments = string.Join(' ', parts, count, parts.Length - count).Trim();

                if (FindExisting(candidate) is { } path)
                {
                    return (path, arguments);
                }

                // Program lists, e.g. Winlogon "Userinit"
                var comma = candidate.IndexOf(',');

                if (comma > 0 && FindExisting(candidate[..comma]) is { } pathBeforeComma)
                {
                    return (pathBeforeComma, arguments);
                }
            }

            var firstPart = parts[0].TrimEnd(',');

            return (GetFullPathCandidates(firstPart).FirstOrDefault(), string.Join(' ', parts.Skip(1)).Trim());
        }

        // Also with ".exe" appended; network paths are not checked (see CyFileForensic.IsNetworkPath)
        private static string? FindExisting(string path)
        {
            foreach (var candidate in GetFullPathCandidates(path))
            {
                if (CyFileForensic.IsNetworkPath(candidate))
                {
                    continue;
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                if (!Path.HasExtension(candidate) && File.Exists(candidate + ExecutableExtension))
                {
                    return candidate + ExecutableExtension;
                }
            }

            return null;
        }

        // In the order Windows uses them
        private static IEnumerable<string> GetFullPathCandidates(string path)
        {
            path = path.Trim();

            if (path.Length == 0)
            {
                yield break;
            }

            // NT object path, e.g. "\??\C:\Windows\system32\app.exe"
            if (path.StartsWith(NtObjectPrefix, StringComparison.Ordinal))
            {
                path = path[NtObjectPrefix.Length..];
            }

            // E.g. "\SystemRoot\System32\app.exe"
            if (path.StartsWith(SystemRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                yield return Path.Combine(WindowsDirectory, path[SystemRootPrefix.Length..]);
                yield break;
            }

            if (Path.IsPathFullyQualified(path))
            {
                yield return path;
                yield break;
            }

            // Without drive: on the system drive
            if (Path.IsPathRooted(path))
            {
                yield return Path.Combine(Path.GetPathRoot(WindowsDirectory) ?? string.Empty, path.TrimStart('\\', '/'));
                yield break;
            }

            // File name only: system search path
            if (path.IndexOfAny(['\\', '/']) < 0)
            {
                yield return Path.Combine(SystemDirectory, path);
                yield return Path.Combine(WindowsDirectory, path);
                yield break;
            }

            // Relative to the Windows directory, e.g. "System32\svchost.exe" of service command lines
            yield return Path.Combine(WindowsDirectory, path);
        }

        [GeneratedRegex("%([^%]+)%")]
        private static partial Regex RegExVariable();
    }
}
