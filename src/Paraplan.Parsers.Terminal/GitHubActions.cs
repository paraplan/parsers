namespace Paraplan.Parsers.Terminal;

public enum AnnotationLevel
{
    Notice,
    Warning,
    Error,
}

/// <summary>
/// Workflow commands, which GitHub Actions reads from the log, and the job summary shown on the run's page.
/// See <see href="https://docs.github.com/actions/reference/workflow-commands-for-github-actions"/>.
/// </summary>
/// <param name="summaryPath">The file in <c>GITHUB_STEP_SUMMARY</c>; null outside GitHub Actions.</param>
public sealed class GitHubActions(string? summaryPath)
{
    public const string EndGroup = "::endgroup::";

    public static GitHubActions FromEnvironment() => new(Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY"));

    /// <summary>Starts a collapsible group of log lines, up to <see cref="EndGroup"/>.</summary>
    public static string Group(string title) => $"::group::{Data(title)}";

    /// <summary>A message shown on the run's page and in the pull request, not only in the log.</summary>
    public static string Annotation(AnnotationLevel level, string text, string? title = null)
    {
        var command = level.ToString().ToLowerInvariant();
        return title is null
            ? $"::{command}::{Data(text)}"
            : $"::{command} title={Property(title)}::{Data(text)}";
    }

    /// <summary>Adds Markdown to the summary of the job; does nothing outside GitHub Actions.</summary>
    public void AppendSummary(string markdown)
    {
        if (!string.IsNullOrEmpty(summaryPath))
            File.AppendAllText(summaryPath, markdown);
    }

    /// <summary>A command ends at a line break and treats «%» specially.</summary>
    private static string Data(string text) =>
        text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");

    /// <summary>A property such as the title also ends at «:» and «,».</summary>
    private static string Property(string text) =>
        Data(text).Replace(":", "%3A").Replace(",", "%2C");
}
