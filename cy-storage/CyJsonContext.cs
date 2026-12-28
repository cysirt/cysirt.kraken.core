using System.Text.Json;
using System.Text.Json.Serialization;

namespace cysirt.kraken.core
{
    // Source generated for trimming; the types are discovered from ICyDataContainer and its registered derived types
    [JsonSourceGenerationOptions(
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = false)]
    [JsonSerializable(typeof(ICyDataContainer))]
    internal sealed partial class CyJsonContext : JsonSerializerContext
    {
        /// <summary>
        /// Settings of all output formats, so JSON and SQLite have the same names and values.
        /// </summary>
        public static CyJsonContext Output { get; } = new(new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,

            Converters = { new CyJsonStringConverter() }
        });
    }
}
