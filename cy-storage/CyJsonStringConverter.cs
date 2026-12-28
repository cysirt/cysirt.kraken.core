using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Writes unpaired UTF-16 surrogates (possible in NTFS file names and registry values) as "[U+D800]".
    /// </summary>
    /// <remarks>
    /// The JSON writer would replace them with U+FFFD, so different names would look the same; JSON escapes ("\uD800")
    /// make many readers reject the whole file.
    /// </remarks>
    internal sealed class CyJsonStringConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString();

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(MarkUnpairedSurrogates(value));
        }

        // Without these, a string converter makes every dictionary with string keys fail to serialize
        public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString()!;

        public override void WriteAsPropertyName(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WritePropertyName(MarkUnpairedSurrogates(value));
        }

        public static string MarkUnpairedSurrogates(string value)
        {
            var first = value.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF');

            if (first < 0 || !HasUnpairedSurrogate(value, first))
            {
                return value;
            }

            var builder = new StringBuilder(value.Length + 16);

            builder.Append(value, 0, first);

            for (int i = first; i < value.Length; i++)
            {
                var c = value[i];

                if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    builder.Append(c).Append(value[++i]);
                }
                else if (char.IsSurrogate(c))
                {
                    builder.Append(CultureInfo.InvariantCulture, $"[U+{(int)c:X4}]");
                }
                else
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static bool HasUnpairedSurrogate(string value, int start)
        {
            for (int i = start; i < value.Length; i++)
            {
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    i++;
                }
                else if (char.IsSurrogate(value[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
