using Paraplan.Parsers.Vstu.Fetching;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu;

/// <summary>Plain lines, one per event, for a terminal and for CI alike.</summary>
/// <remarks>
/// Errors go to stderr as «ERROR …»: the Source check collects them into its issue by that prefix.
/// In GitHub Actions errors and warnings are also written as workflow commands, so they show up as annotations.
/// </remarks>
internal sealed class Log
{
    private static readonly bool GitHubActions = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    // Warnings repeat week after week; the log shows this many, the JSON has them all.
    private const int MaxWarnings = 30;

    public void Start()
    {
        Console.WriteLine($"Paraplan · Vitebsk State Technological University schedule parser · v{ParserInfo.Version}");
        Console.WriteLine();
    }

    public void Stage(string title) => Console.WriteLine($"▸ {title}");

    public void Retry(string message) => Console.WriteLine($"  retry: {message}");

    public void Progress(int done, int total, TimeSpan elapsed) =>
        Console.WriteLine($"  {done}/{total} groups, {Show(elapsed)}");

    public void Failed(string endpoint, string message, bool archived) =>
        Console.WriteLine($"  {endpoint}: failed — {message}{(archived ? "; the archived response stands in" : "")}");

    public void FetchFinished(IReadOnlyList<Fetched> fetched, int failed, TimeSpan elapsed)
    {
        foreach (var file in fetched.Where(f => f.Status != FetchStatus.Unchanged))
            Console.WriteLine($"  {file.Status,-9} {file.Endpoint}");

        var counts = fetched.GroupBy(f => f.Status).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
        var failures = failed > 0 ? $", {failed} failed" : "";
        Console.WriteLine($"  {fetched.Count} responses ({string.Join(", ", counts)}{failures}) in {Show(elapsed)}");
        Console.WriteLine();
    }

    public void ReadArchive(DirectoryInfo data, int responses)
    {
        Console.WriteLine("▸ Reading the last run's responses");
        Console.WriteLine($"  {responses} responses in {data.FullName}");
        Console.WriteLine();
    }

    public void Parsed(ParsedSchedule parsed, DateOnly? from, TimeSpan elapsed)
    {
        Console.WriteLine("▸ Parsing");
        if (parsed.Week is { } week)
            Console.WriteLine($"  week {week.Number} of {WeekCycle.Length} on {week.Date:yyyy-MM-dd}");

        foreach (var list in parsed.Groups.GroupBy(g => g.List))
            Console.WriteLine($"  {list.Key}: {list.Count()} groups");

        var lessons = parsed.Days.Sum(d => d.Lessons.Count);
        var range = from is { } start ? $"from {start:yyyy-MM-dd}" : "past included";
        Console.WriteLine($"  {parsed.Groups.Count} groups, {parsed.Days.Count} group days, {lessons} classes, {range}, in {Show(elapsed)}");

        foreach (var warning in parsed.Warnings.Take(MaxWarnings))
        {
            Console.WriteLine($"  warning: {warning}");
            if (GitHubActions)
                Console.WriteLine($"::warning::{Escape(warning)}");
        }

        if (parsed.Warnings.Count > MaxWarnings)
            Console.WriteLine($"  … and {parsed.Warnings.Count - MaxWarnings} more warnings, see the JSON output.");

        Console.WriteLine();
    }

    public void Written(FileInfo output) => Console.WriteLine($"Parsed data written to {output.FullName}.");

    public void Finished(IReadOnlyList<string> errors, TimeSpan elapsed)
    {
        foreach (var error in errors)
        {
            Console.Error.WriteLine($"ERROR {error}");
            if (GitHubActions)
                Console.WriteLine($"::error::{Escape(error)}");
        }

        Console.WriteLine($"{errors.Count} errors · total {Show(elapsed)}.");
    }

    public static string Show(TimeSpan elapsed) =>
        elapsed < TimeSpan.FromSeconds(1) ? $"{elapsed.TotalMilliseconds:0} ms" : $"{elapsed.TotalSeconds:0.0} s";

    /// <summary>Workflow commands end at a line break and treat «%» specially.</summary>
    private static string Escape(string text) =>
        text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
}
