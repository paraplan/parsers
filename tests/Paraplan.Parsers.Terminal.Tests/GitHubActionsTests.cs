namespace Paraplan.Parsers.Terminal.Tests;

public class GitHubActionsTests
{
    [Fact]
    public void Escapes_line_breaks_and_percent_in_messages() =>
        Assert.Equal(
            "::error::100%25 failed%0D%0Anext line",
            GitHubActions.Annotation(AnnotationLevel.Error, "100% failed\r\nnext line"));

    [Fact]
    public void Escapes_colons_and_commas_in_titles() =>
        Assert.Equal(
            "::warning title=Merge%3A ambiguous%2C twice::text: here, too",
            GitHubActions.Annotation(AnnotationLevel.Warning, "text: here, too", "Merge: ambiguous, twice"));

    [Fact]
    public void Groups_are_one_line() =>
        Assert.Equal("::group::Fetch%0Afiles", GitHubActions.Group("Fetch\nfiles"));

    [Fact]
    public void Summary_is_appended_to_the_file()
    {
        using var dir = new TempDirectory();
        var path = Path.Combine(dir, "summary.md");
        var github = new GitHubActions(path);

        github.AppendSummary("one\n");
        github.AppendSummary("two\n");

        Assert.Equal("one\ntwo\n", File.ReadAllText(path));
    }

    [Fact]
    public void Summary_is_skipped_outside_GitHub_Actions() =>
        new GitHubActions(null).AppendSummary("nowhere");
}
