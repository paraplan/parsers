using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu.Tests.Parsing;

public class WeekCycleTests
{
    // As the API said on Sunday, 6 December 2026: the 2nd week («знаменатель»).
    private static readonly WeekCycle Week = new(new DateOnly(2026, 12, 6), 2);

    [Theory]
    [InlineData("2026-11-30", 2)] // Monday of the same week.
    [InlineData("2026-12-06", 2)]
    [InlineData("2026-12-07", 3)]
    [InlineData("2026-12-14", 4)]
    [InlineData("2026-12-21", 1)] // The cycle starts over.
    [InlineData("2026-12-23", 1)]
    [InlineData("2026-11-23", 1)] // Back in time too.
    [InlineData("2026-11-22", 4)] // A Sunday belongs to the week before it.
    [InlineData("2026-09-03", 1)] // The semester starts in a 1st week.
    public void Counts_weeks_from_the_known_one(string date, int number) =>
        Assert.Equal(number, Week.NumberOf(DateOnly.Parse(date)));

    [Theory]
    [InlineData("Всегда", 1, true)]
    [InlineData("Всегда", 4, true)]
    [InlineData("Числитель", 1, true)]
    [InlineData("Числитель", 3, true)]
    [InlineData("Числитель", 2, false)]
    [InlineData("Знаменатель", 2, true)]
    [InlineData("Знаменатель", 4, true)]
    [InlineData("Знаменатель", 3, false)]
    [InlineData("Первая", 1, true)]
    [InlineData("Первая", 3, false)]
    [InlineData("Третья", 3, true)]
    [InlineData("Четвертая", 4, true)]
    [InlineData("Четвёртая", 4, true)]
    public void Tells_which_weeks_a_rule_runs_in(string weekType, int number, bool expected) =>
        Assert.Equal<bool?>(expected, WeekCycle.Matches(weekType, number));

    [Fact]
    public void Does_not_guess_an_unknown_week_type() =>
        Assert.Null(WeekCycle.Matches("Пятая", 1));

    [Theory]
    [InlineData("2026-12-07", 0)] // Monday
    [InlineData("2026-12-12", 5)] // Saturday
    [InlineData("2026-12-06", 6)] // Sunday
    public void Counts_days_from_Monday_like_the_API(string date, int index) =>
        Assert.Equal(index, WeekCycle.DayIndex(DateOnly.Parse(date)));

    [Theory]
    [InlineData("1", 1)]
    [InlineData("4", 4)]
    [InlineData("0", null)]
    [InlineData("5", null)]
    [InlineData("", null)]
    public void Reads_the_current_week(string numberOfWeek, int? expected)
    {
        var cycle = WeekCycle.From(new ApiWeek { NumberOfWeek = numberOfWeek, Date = new DateOnly(2026, 12, 6) });
        Assert.Equal(expected, cycle?.Number);
    }
}
