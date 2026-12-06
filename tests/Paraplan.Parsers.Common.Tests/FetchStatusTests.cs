namespace Paraplan.Parsers.Common.Tests;

public class FetchStatusTests
{
    [Fact]
    public void Content_without_a_previous_version_is_new() =>
        Assert.Equal(FetchStatus.New, FetchStatuses.Compare(null, "aaa"));

    [Fact]
    public void The_same_content_is_unchanged() =>
        Assert.Equal(FetchStatus.Unchanged, FetchStatuses.Compare("aaa", "aaa"));

    [Fact]
    public void Other_content_is_a_change() =>
        Assert.Equal(FetchStatus.Changed, FetchStatuses.Compare("aaa", "bbb"));
}
