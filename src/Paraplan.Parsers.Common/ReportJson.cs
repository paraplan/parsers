using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paraplan.Parsers.Common;

/// <summary>How every parser writes its parsed data, so the outputs read alike.</summary>
public static class ReportJson
{
    /// <summary>
    /// camelCase fields, indented, Cyrillic as it is, no null fields, enums by name, dates as «2026-12-03»
    /// and times as «09:25».
    /// </summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(), new TimeConverter() },
    };

    /// <summary>Writes <paramref name="report"/> to <paramref name="output"/>, creating its folder if needed.</summary>
    public static void Write(FileInfo output, string report)
    {
        output.Directory?.Create();
        File.WriteAllText(output.FullName, report);
    }

    /// <summary>«09:25», 24-hour, without seconds.</summary>
    private sealed class TimeConverter : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            TimeOnly.ParseExact(reader.GetString()!, "HH:mm", CultureInfo.InvariantCulture);

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
