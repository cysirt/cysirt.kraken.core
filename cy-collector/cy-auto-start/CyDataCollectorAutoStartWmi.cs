using System.Text.RegularExpressions;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "WMI": permanent WMI event consumers that run a command line or a script (root\subscription).
    /// A consumer is enabled if it is bound to an event filter.
    /// </summary>
    internal sealed partial class CyDataCollectorAutoStartWmi : CyDataCollectorAutoStartCategory
    {
        private const string Namespace = @"root\subscription";
        private const int MaximumScriptTextLength = 512;

        public override string Name => "WMI";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            try
            {
                using var connection = new CyWmiConnection($@"\\.\{Namespace}");

                var boundConsumers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var binding in connection.CreateQuery("SELECT Consumer FROM __FilterToConsumerBinding", CyCancellation.Token))
                {
                    using var _ = binding;

                    if (binding["Consumer"] is string consumerPath && RegExConsumerPath().Match(consumerPath) is { Success: true } match)
                    {
                        boundConsumers.Add(ConsumerId(match.Groups[1].Value, match.Groups[2].Value.Replace(@"\\", @"\").Replace("\\\"", "\"")));
                    }
                }

                foreach (var consumer in connection.CreateQuery("SELECT * FROM CommandLineEventConsumer", CyCancellation.Token))
                {
                    using var _ = consumer;

                    var name = consumer["Name"] as string;
                    var commandLine = consumer["CommandLineTemplate"] as string;
                    var executablePath = consumer["ExecutablePath"] as string;

                    var launchString = string.IsNullOrWhiteSpace(commandLine) ? executablePath : commandLine;
                    var imagePath = string.IsNullOrWhiteSpace(executablePath) ? CyExecutablePath.FromLaunchString(commandLine) : CyExecutablePath.FromModuleName(executablePath);

                    context.Add(Name, $@"{Namespace}\CommandLineEventConsumer", name, launchString, imagePath, boundConsumers.Contains(ConsumerId("CommandLineEventConsumer", name)));
                }

                foreach (var consumer in connection.CreateQuery("SELECT * FROM ActiveScriptEventConsumer", CyCancellation.Token))
                {
                    using var _ = consumer;

                    var name = consumer["Name"] as string;
                    var scriptFileName = consumer["ScriptFileName"] as string;
                    var scriptText = consumer["ScriptText"] as string;

                    var launchString = !string.IsNullOrWhiteSpace(scriptFileName)
                        ? scriptFileName
                        : $"{consumer["ScriptingEngine"]}: {(scriptText?.Length > MaximumScriptTextLength ? scriptText[..MaximumScriptTextLength] : scriptText)}";

                    var imagePath = string.IsNullOrWhiteSpace(scriptFileName) ? null : Environment.ExpandEnvironmentVariables(scriptFileName);

                    context.Add(Name, $@"{Namespace}\ActiveScriptEventConsumer", name, launchString, imagePath, boundConsumers.Contains(ConsumerId("ActiveScriptEventConsumer", name)));
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Information($"WMI event consumers in \"{Namespace}\" not accessible (reason: \"{e.ToMessage()}\")");
            }
        }

        private static string ConsumerId(string className, string? name) => $"{className}.{name}";

        /// <summary>
        /// Consumer reference of a binding, e.g. "\\.\root\subscription:CommandLineEventConsumer.Name="Updater"".
        /// </summary>
        [GeneratedRegex(@"(\w+EventConsumer)\.Name=""((?:[^""\\]|\\.)*)""", RegexOptions.IgnoreCase)]
        private static partial Regex RegExConsumerPath();
    }
}
