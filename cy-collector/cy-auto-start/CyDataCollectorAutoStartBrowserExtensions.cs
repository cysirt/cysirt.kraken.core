using System.Text.Json;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// "Browser Extensions": installed extensions of the browsers whose history is collected. Not in Autoruns.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartBrowserExtensions : CyDataCollectorAutoStartCategory
    {
        private const string MessagePrefix = "__MSG_";

        public override string Name => "Browser Extensions";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var user in context.Users)
            {
                foreach (var browser in CyDataCollectorBrowserHistoryCatalog.Browsers)
                {
                    if (user.Variables?.GetValueOrDefault(browser.Variable) is not { } baseFolder || CyFileForensic.IsNetworkPath(baseFolder))
                    {
                        continue;
                    }

                    CyCancellation.ThrowIfRequested();

                    var folder = Path.Combine(baseFolder, browser.Path);

                    try
                    {
                        if (browser.Engine == CyDataCollectorBrowserHistoryEngine.Chromium)
                        {
                            foreach (var (profile, _, _) in CyDataCollectorBrowserHistoryChromium.FindProfiles(folder))
                            {
                                CollectChromium(context, browser.Name, profile, user);
                            }
                        }
                        else
                        {
                            foreach (var (profile, _, _) in CyDataCollectorBrowserHistoryFirefox.FindProfiles(folder))
                            {
                                CollectFirefox(context, browser.Name, profile, user);
                            }
                        }
                    }
                    catch (Exception e) when (e is UnauthorizedAccessException or IOException)
                    {
                        CyLog.Information($"Extensions of browser \"{browser.Name}\" of user \"{user.Name}\" not accessible (reason: \"{e.ToMessage()}\")");
                    }
                }
            }
        }

        // The settings of the profile also have extensions loaded from other folders
        private void CollectChromium(CyDataCollectorAutoStartContext context, string browser, string profile, CyUserProfile user)
        {
            foreach (var fileName in new[] { "Secure Preferences", "Preferences" }.Select(name => Path.Combine(profile, name)).Where(File.Exists))
            {
                using var preferences = ReadJson(fileName);

                if (preferences == null || GetProperty(preferences.RootElement, "extensions", "settings") is not { ValueKind: JsonValueKind.Object } settings)
                {
                    continue;
                }

                foreach (var setting in settings.EnumerateObject())
                {
                    CyCancellation.ThrowIfRequested();

                    // Relative to "Extensions" or, for extensions loaded by a developer, a full path; without for removed ones
                    if (GetString(setting.Value, "path") is not { Length: > 0 } path)
                    {
                        continue;
                    }

                    var folder = Path.IsPathFullyQualified(path) ? path : Path.Combine(profile, "Extensions", path);

                    // Components of the browser itself, in its program folder
                    if (GetProperty(setting.Value, "location") is { ValueKind: JsonValueKind.Number } location && location.TryGetInt32(out var value) && value is 5 or 10)
                    {
                        continue;
                    }

                    var manifestFile = Path.Combine(folder, "manifest.json");
                    var isNetworkPath = CyFileForensic.IsNetworkPath(folder);

                    using var manifest = !isNetworkPath && File.Exists(manifestFile) ? ReadJson(manifestFile) : null;

                    var root = manifest?.RootElement ?? GetProperty(setting.Value, "manifest");
                    var name = root is { } element ? GetName(element, folder, isNetworkPath) : null;

                    // Older versions have a state, newer ones the reasons why it is disabled
                    var enabled = GetProperty(setting.Value, "state") is not { ValueKind: JsonValueKind.Number } state || state.TryGetInt32(out var number) && number == 1;

                    if (GetProperty(setting.Value, "disable_reasons") is { } reasons)
                    {
                        enabled = reasons.ValueKind == JsonValueKind.Array ? reasons.GetArrayLength() == 0 : reasons.ValueKind == JsonValueKind.Number && reasons.TryGetInt32(out var flags) && flags == 0;
                    }

                    context.Add(Name, profile, $"{browser}: {name ?? setting.Name}", setting.Name, manifestFile, enabled, GetTime(manifestFile, isNetworkPath), user);
                }

                return;
            }
        }

        // Add-ons of the browser itself ("app-builtin", "app-system-defaults") are not installed
        private void CollectFirefox(CyDataCollectorAutoStartContext context, string browser, string profile, CyUserProfile user)
        {
            var fileName = Path.Combine(profile, "extensions.json");

            using var extensions = File.Exists(fileName) ? ReadJson(fileName) : null;

            if (extensions == null || GetProperty(extensions.RootElement, "addons") is not { ValueKind: JsonValueKind.Array } addons)
            {
                return;
            }

            foreach (var addon in addons.EnumerateArray())
            {
                CyCancellation.ThrowIfRequested();

                if (GetString(addon, "type") != "extension" || GetString(addon, "location") is not { } location ||
                    location.StartsWith("app-builtin", StringComparison.Ordinal) || location.StartsWith("app-system", StringComparison.Ordinal))
                {
                    continue;
                }

                var id = GetString(addon, "id");
                var name = GetProperty(addon, "defaultLocale") is { } locale ? GetString(locale, "name") : null;
                var path = GetString(addon, "path");

                context.Add(Name, profile, $"{browser}: {name ?? id}", id, path, GetProperty(addon, "active") is { ValueKind: JsonValueKind.True },
                    path != null ? GetTime(path, CyFileForensic.IsNetworkPath(path)) : null, user);
            }
        }

        // Names can refer to the messages of the default language, e.g. "__MSG_appName__"
        private static string? GetName(JsonElement manifest, string folder, bool isNetworkPath)
        {
            var name = GetString(manifest, "name");

            if (name == null || !name.StartsWith(MessagePrefix, StringComparison.Ordinal) || isNetworkPath || GetString(manifest, "default_locale") is not { } locale)
            {
                return name;
            }

            var fileName = Path.Combine(folder, "_locales", locale, "messages.json");

            using var messages = File.Exists(fileName) ? ReadJson(fileName) : null;

            if (messages?.RootElement.ValueKind != JsonValueKind.Object)
            {
                return name;
            }

            var key = name[MessagePrefix.Length..].TrimEnd('_');
            var message = messages.RootElement.EnumerateObject().FirstOrDefault(item => string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase));

            return message.Value.ValueKind == JsonValueKind.Object ? GetString(message.Value, "message") ?? name : name;
        }

        private static DateTimeOffset? GetTime(string fileName, bool isNetworkPath) =>
            !isNetworkPath && File.Exists(fileName) ? CyFileForensic.GetTimes(fileName).LastWriteTime.ToDateTimeOffset() : null;

        /// <returns>Null if the file is not valid JSON.</returns>
        private static JsonDocument? ReadJson(string fileName)
        {
            try
            {
                using var stream = CyFileForensic.OpenRead(fileName);

                return JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            }
            catch (JsonException e)
            {
                CyLog.Warning($"Reading \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");

                return null;
            }
        }

        private static JsonElement? GetProperty(JsonElement element, params string[] path)
        {
            foreach (var name in path)
            {
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
                {
                    return null;
                }

                element = value;
            }

            return element;
        }

        private static string? GetString(JsonElement element, string name) =>
            GetProperty(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }
}
