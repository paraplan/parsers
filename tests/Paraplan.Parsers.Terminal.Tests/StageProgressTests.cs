namespace Paraplan.Parsers.Terminal.Tests;

public class StageProgressTests
{
    private readonly ManualTime _time = new();

    [Fact]
    public void Counts_without_a_total() =>
        Assert.Equal("0 files", new StageProgress("Fetch", null, "files", _time).Counts());

    [Fact]
    public void Estimates_the_time_left_from_the_speed()
    {
        var progress = new StageProgress("Fetch", 96, "files", _time);
        for (var i = 0; i < 48; i++)
            progress.Advance();
        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal("48/96 files · 4.8 files/s · ≈ 10 s left", progress.Counts());
    }

    [Fact]
    public void Learns_the_total_later()
    {
        var progress = new StageProgress("Discovery", null, "pages", _time);
        progress.Advance("faculties");
        progress.SetTotal(14);

        Assert.Equal("1/14 pages", progress.Counts());
        Assert.Equal("faculties", progress.Item);
    }
}
