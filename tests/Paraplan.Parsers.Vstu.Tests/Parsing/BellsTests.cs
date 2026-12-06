using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu.Tests.Parsing;

public class BellsTests
{
    [Theory]
    [InlineData(1, "08:00", "09:35")]
    [InlineData(4, "14:00", "15:35")]
    [InlineData(7, "19:15", "20:50")]
    public void Knows_the_bell_times(int number, string start, string end)
    {
        var bells = Bells.Of(number);
        Assert.NotNull(bells);
        Assert.Equal((TimeOnly.Parse(start), TimeOnly.Parse(end)), bells.Value);
    }

    [Fact]
    public void Moves_a_class_by_its_offset() =>
        Assert.Equal((new TimeOnly(8, 10), new TimeOnly(9, 45)), Bells.Of(1, offsetMinutes: 10)!.Value);

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Does_not_guess_an_unknown_class_number(int number) =>
        Assert.Null(Bells.Of(number));
}
