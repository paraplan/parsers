namespace Paraplan.Parsers.Common.Tests;

public class OutputPeriodTests
{
    [Fact]
    public void Starts_yesterday_by_default()
    {
        // Late in the evening by UTC is already the next day in Vitebsk: yesterday by UTC still keeps all of today.
        var time = new FixedTime(new DateTimeOffset(2026, 12, 3, 22, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 12, 2), OutputPeriod.Start(includePast: false, time));
    }

    [Fact]
    public void Keeps_the_past_when_asked() =>
        Assert.Null(OutputPeriod.Start(includePast: true));

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
