using System.Text;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu.Tests.Snapshots;

/// <summary>
/// The whole parse of the fixtures, past included: a full-time group over its semester and two part-time groups
/// with their exams. A change to any rule shows up here wherever it lands.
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
        text.AppendLine($"Week {parsed.Week?.Number} on {parsed.Week?.Date:yyyy-MM-dd}");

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
                .AppendLine($"{group.Name} ({group.Id}) · {group.List} · {group.StudyForm} · {group.Level} · course {group.Course}")
                .AppendLine($"  {group.Faculty} · {group.Specialty}")
                .AppendLine($"  {days.Count} days, {days.Count(d => d.Lessons.Count == 0)} without classes");

            foreach (var day in days.Where(d => d.Lessons.Count > 0))
            {
                text.AppendLine($"  {day.Date:yyyy-MM-dd ddd}");
                foreach (var l in day.Lessons)
                {
                    var audience = l.Audience is null ? "" : $" [{l.Audience}]";
                    text.AppendLine(
                        $"    #{l.Number} {l.Start:HH:mm}–{l.End:HH:mm} {l.Type?.ToString() ?? "?"} «{l.Subject}»{audience}" +
                        $" · {l.Teacher} · {l.Room} · {string.Join(",", l.Ids)}");
                }
            }
        }

        return text.ToString();
    }
}
