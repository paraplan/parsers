using System.Text;
using Paraplan.Parsers.Vsce.Parsing;

namespace Paraplan.Parsers.Vsce.Tests.Snapshots;

/// <summary>
/// The whole parse of the fixtures, past included: a weekday of both departments, a Saturday, a day of one department.
/// A change to any rule shows up here wherever it lands.
/// </summary>
/// <remarks>Written as plain lines, one per group, day and class, so a diff reads like a list of what changed.</remarks>
public class SnapshotTests
{
    [Fact]
    public Task Parses_the_fixtures() =>
        Verify(Describe(FixtureTests.Parse()))
            .UseFileName("fixtures");

    private static string Describe(ParsedSchedule parsed)
    {
        var text = new StringBuilder();
        text.AppendLine("Published");
        foreach (var day in parsed.Published)
            text.AppendLine($"  {day.Date:yyyy-MM-dd ddd} {string.Join(", ", day.Areas)} · bells «{day.Bells}»");

        text.AppendLine().AppendLine("Problems");
        foreach (var problem in parsed.Problems)
            text.AppendLine($"  {problem}");

        text.AppendLine().AppendLine("Warnings");
        foreach (var warning in parsed.Warnings)
            text.AppendLine($"  {warning}");

        foreach (var group in parsed.Groups)
        {
            var days = parsed.Days.Where(d => d.Group == group.Name).ToList();
            text.AppendLine()
                .AppendLine($"{group.Name} ({group.Id}) · {group.FullName} · {group.Area} · {group.StudyForm} · course {group.Course}")
                .AppendLine($"  {days.Count} days, {days.Count(d => d.Lessons.Count == 0)} without classes");

            foreach (var day in days.Where(d => d.Lessons.Count > 0))
            {
                text.AppendLine($"  {day.Date:yyyy-MM-dd ddd}");
                foreach (var l in day.Lessons)
                {
                    var hours = l.Hours == 1 ? $"{l.Number}" : $"{l.Number}–{l.LastNumber}";
                    var audience = l.Audience is null ? "" : $" [{l.Audience}]";
                    var type = l.Type is { } known ? $" {known}" : "";
                    text.AppendLine($"    #{hours} {Time(l.Start)}–{Time(l.End)}{type} «{l.Subject}»{audience} · {l.Teacher} · {l.Room}");
                }
            }
        }

        return text.ToString();
    }

    private static string Time(TimeOnly? time) => time?.ToString("HH:mm") ?? "?";
}
