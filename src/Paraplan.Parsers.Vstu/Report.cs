using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu;

/// <summary>An API response the run used: the archive keeps it as <c>raw/vstu/objects/{first two chars}/{hash}.json</c>.</summary>
/// <param name="Error">Why the latest request failed, when an archived response stands in; null when it is fresh.</param>
public sealed record SourceResponse(string Endpoint, string Sha256, string? Error = null);

/// <summary>Writes the result as JSON: for review, CI artifacts and, later, the backend contract.</summary>
/// <remarks>Shaped like the VSU parser's output, so the two read alike.</remarks>
public static class Report
{
    /// <summary>Bump when the JSON shape changes in a way readers have to know about.</summary>
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(), new TimeConverter() },
    };

    public static void Write(FileInfo output, ParsedSchedule parsed, IReadOnlyList<SourceResponse> sources, DateOnly? from)
    {
        output.Directory?.Create();
        File.WriteAllText(output.FullName, ToJson(parsed, sources, from, DateTimeOffset.UtcNow));
    }

    /// <param name="from">The first day in the output; null when the past is included.</param>
    public static string ToJson(ParsedSchedule parsed, IReadOnlyList<SourceResponse> sources, DateOnly? from, DateTimeOffset generatedAt) =>
        JsonSerializer.Serialize(new
        {
            SchemaVersion,
            Parser = $"parser-vstu {VstuBrand.Brand.Version}",
            GeneratedAt = generatedAt,
            From = from,
            Week = parsed.Week is { } week ? new { week.Date, week.Number } : null,
            Sources = sources,
            parsed.Groups,
            Days = parsed.Days.Select(d => new
            {
                d.Group,
                d.Date,
                Lessons = d.Lessons.Select(l => new
                {
                    l.Number, l.Start, l.End, l.Audience, l.Subject, l.Type, l.Teacher, l.Room, l.Ids,
                }),
            }),
            Problems = parsed.Problems.Count > 0 ? parsed.Problems : null,
            Warnings = parsed.Warnings.Count > 0 ? parsed.Warnings : null,
        }, Json);

    /// <summary>«09:25», 24-hour, without seconds.</summary>
    private sealed class TimeConverter : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            TimeOnly.ParseExact(reader.GetString()!, "HH:mm", CultureInfo.InvariantCulture);

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
