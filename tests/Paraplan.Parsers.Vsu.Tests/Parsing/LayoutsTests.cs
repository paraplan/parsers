using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Parsing;

public class LayoutsTests
{
    [Theory]
    [InlineData("pedagogicheskij-full-time-1")]
    [InlineData("obucheniya-inostrannykh-grazhdan-full-time-1")] // «SCHEDULE (…)» in English.
    [InlineData("magistratura-distance-2")] // The link says «Расписание сессии», the file is a week of classes.
    public void Tells_a_class_schedule(string fixture) =>
        Assert.Equal(Layout.Classes, Layouts.Detect(Sheet.Load(Fixture.Timetable(fixture))));

    [Theory]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-exams-1", ".xlsx")]
    [InlineData("pedagogicheskij-credits-1", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-io", ".xls")]
    [InlineData("obucheniya-inostrannykh-grazhdan-exams-1", ".xlsx")] // «Date» and «EXAMINATION SCHEDULE» in English.
    public void Tells_a_session_schedule(string fixture, string extension) =>
        Assert.Equal(Layout.Session, Layouts.Detect(Sheet.Load(Fixture.Assessment(fixture, extension))));

    [Fact]
    public void Tells_something_that_is_not_a_schedule()
    {
        // Like «Подгруппы по кандидатскому»: a list of people, no title with a week and no «Дата».
        var sheet = Sheet.FromRows(
        [
            ["Подгруппы по кандидатскому минимуму"],
            ["№", "ФИО", "Группа"],
            ["1", "Иванов И. И.", "Психология"],
        ]);

        Assert.Equal(Layout.Unknown, Layouts.Detect(sheet));
    }
}
