using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu;

/// <summary>One schedule file and what became of it: parsed data, or the reason it could not be parsed.</summary>
/// <param name="Sha256">Content hash: the file is <c>raw/vsu/objects/{first two chars}/{hash}.xlsx</c>.</param>
/// <param name="Published">When this version of the file appeared on the site; the newer one wins a tie.</param>
/// <param name="Problems">Plausibility problems; empty when the data looks right.</param>
/// <param name="Error">Why the file could not be parsed; null when it was.</param>
/// <param name="FetchError">
/// Why the latest download failed, when an earlier version from the archive stands in; null when the file is fresh.
/// </param>
public sealed record ParsedFile(
    ScheduleFile File,
    string Sha256,
    DateTimeOffset Published,
    Timetable? Timetable,
    AssessmentSchedule? Assessments,
    IReadOnlyList<string> Problems,
    string? Error,
    string? FetchError = null);

/// <summary>Writes the result as JSON: for review, CI artifacts and, later, the backend contract.</summary>
/// <remarks>
/// The merged schedule is the product; <c>files</c> says where it came from and what went wrong.
/// </remarks>
public static class Report
{
    /// <summary>Bump when the JSON shape changes in a way readers have to know about.</summary>
    public const int SchemaVersion = 4;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(), new TimeConverter() },
    };

    public static void Write(FileInfo output, IReadOnlyList<ParsedFile> files, MergedSchedule merged, DateOnly? from)
    {
        output.Directory?.Create();
        File.WriteAllText(output.FullName, ToJson(files, merged, from, DateTimeOffset.UtcNow));
    }

    /// <param name="from">The first day in the output; null when the past is included.</param>
    public static string ToJson(IReadOnlyList<ParsedFile> files, MergedSchedule merged, DateOnly? from, DateTimeOffset generatedAt) =>
        JsonSerializer.Serialize(new
        {
            SchemaVersion,
            Parser = $"parser-vsu {VsuBrand.Brand.Version}",
            GeneratedAt = generatedAt,
            From = from,
            Files = files.Select(f => new
            {
                f.File.Url,
                f.File.Title,
                Faculty = f.File.Faculty.Slug,
                f.File.Kind,
                f.Sha256,
                f.Published,
                f.Error,
                f.FetchError,
                Problems = f.Problems.Count > 0 ? f.Problems : null,
                Groups = (f.Timetable?.Groups ?? f.Assessments?.Groups)?.Count,
                Lessons = f.Timetable?.Lessons.Count,
                Entries = f.Assessments?.Assessments.Count,
            }),
            merged.Groups,
            Days = merged.Days.Select(d => new
            {
                d.Group,
                d.Date,
                d.Source,
                Lessons = d.Lessons.Select(l => new
                {
                    l.Number, l.Start, l.End, l.Subgroups, l.Audience, l.Subject, l.Type, l.Teacher, l.Room,
                }),
            }),
            Sessions = merged.Sessions.Select(s => new
            {
                s.Kind,
                s.Assessment.Group,
                s.Assessment.Subgroups,
                s.Assessment.Date,
                s.Assessment.Start,
                s.Assessment.Subject,
                s.Assessment.IsConsultation,
                s.Assessment.Teachers,
                s.Assessment.Room,
                s.Assessment.Note,
                s.Source,
            }),
            merged.Decisions,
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
