using System.Text.Json;
using Paraplan.Parsers.Vsce.Parsing;

namespace Paraplan.Parsers.Vsce;

/// <summary>A day the run used: the archive keeps its response as <c>raw/vsce/objects/{first two chars}/{hash}.json</c>.</summary>
/// <param name="Day">«2026-12-07».</param>
/// <param name="Published">Whether the day has a schedule; null when an archived response stands in.</param>
/// <param name="Error">Why the latest request failed, when an archived response stands in; null when it is fresh.</param>
public sealed record SourceResponse(string Day, string Sha256, bool? Published = null, string? Error = null);

/// <summary>Writes the result as JSON: for review, CI artifacts and, later, the backend contract.</summary>
/// <remarks>Shaped like the other parsers' output, so they read alike.</remarks>
public static class Report
{
    /// <summary>Bump when the JSON shape changes in a way readers have to know about.</summary>
    public const int SchemaVersion = 1;

    public static void Write(FileInfo output, ParsedSchedule parsed, IReadOnlyList<SourceResponse> sources, DateOnly? from) =>
        ReportJson.Write(output, ToJson(parsed, sources, from, DateTimeOffset.UtcNow));

    /// <param name="from">The first day in the output; null when the past is included.</param>
    public static string ToJson(ParsedSchedule parsed, IReadOnlyList<SourceResponse> sources, DateOnly? from, DateTimeOffset generatedAt) =>
        JsonSerializer.Serialize(new
        {
            SchemaVersion,
            Parser = $"parser-vsce {VsceBrand.Brand.Version}",
            GeneratedAt = generatedAt,
            From = from,
            Sources = sources,
            parsed.Published,
            parsed.Groups,
            Days = parsed.Days.Select(d => new
            {
                d.Group,
                d.Date,
                Lessons = d.Lessons.Select(l => new
                {
                    l.Number, l.Hours, l.Start, l.End, l.Audience, l.Subject, l.Type, l.Teacher, l.Room,
                }),
            }),
            Problems = parsed.Problems.Count > 0 ? parsed.Problems : null,
            Warnings = parsed.Warnings.Count > 0 ? parsed.Warnings : null,
        }, ReportJson.Options);
}
