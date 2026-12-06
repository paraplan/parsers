using Paraplan.Parsers.Vsce.Api;
using Paraplan.Parsers.Vsce.Parsing;

namespace Paraplan.Parsers.Vsce.Tests;

/// <summary>
/// Facts about real responses that the parse has to get right, checked against the college's site:
/// Monday 7 December 2026, both departments; Saturday 28 November, «ССО» with Saturday bells;
/// Wednesday 9 December, «ПТО» only, published ahead; Sunday 6 December, no schedule.
/// </summary>
public class FixtureTests
{
    [Fact]
    public void Reads_every_response()
    {
        var snapshot = Snapshot.Read(Fixture.Responses());

        Assert.Empty(snapshot.Problems);
        Assert.Equal(Dates("2026-11-28", "2026-12-07", "2026-12-09"), snapshot.Days.Keys.Order());
        Assert.Equal(Dates("2026-12-06"), snapshot.Unpublished);
    }

    [Fact]
    public void Parses_the_fixtures_without_problems()
    {
        var parsed = Parse();

        Assert.Empty(parsed.Problems);
        Assert.Equal(39, parsed.Groups.Count);
    }

    [Fact]
    public void Two_academic_hours_in_a_row_are_one_class()
    {
        var lesson = Assert.Single(Lessons("ПА-1", "2026-12-07"), l => l.Number == 1);

        Assert.Equal(2, lesson.Hours);
        Assert.Equal(new TimeOnly(9, 0), lesson.Start);
        Assert.Equal(new TimeOnly(10, 40), lesson.End);
        Assert.Equal("Конструир. приборов", lesson.Subject);
        Assert.Equal("Шульженко С. В.", lesson.Teacher);
        Assert.Equal("2.9", lesson.Room);
        Assert.Null(lesson.Audience);
        Assert.Null(lesson.Type);
    }

    [Fact]
    public void Halves_of_a_group_get_their_teachers_by_room()
    {
        var halves = Lessons("ЭУ-2", "2026-12-07").Where(l => l.Number == 1).ToList();

        Assert.Equal(2, halves.Count);
        Assert.All(halves, l => Assert.Equal("ОА и П", l.Subject));
        var first = Assert.Single(halves, l => l.Audience == "подгр. 1");
        Assert.Equal("Тыбербай С. Г.", first.Teacher);
        Assert.Equal("3.9", first.Room);
        var second = Assert.Single(halves, l => l.Audience == "подгр. 2");
        Assert.Equal("Сутович С. Г.", second.Teacher);
        Assert.Equal("3.10", second.Room);
    }

    [Fact]
    public void A_language_section_gets_its_teacher_by_room()
    {
        // The halves of ПА-3 join German and French sections of several groups; teachers list the sections, not ПА-3.
        var languages = Lessons("ПА-3", "2026-12-07").Where(l => l.Number == 9).ToList();

        var german = Assert.Single(languages, l => l.Audience == "подгр. 1");
        Assert.Equal("Ин.язык (нем)", german.Subject);
        Assert.Equal("Зверкова И. В.", german.Teacher);
        Assert.Equal("2.18", german.Room);
        var french = Assert.Single(languages, l => l.Audience == "подгр. 2");
        Assert.Equal("Ин.язык (франц.)", french.Subject);
        Assert.Equal("Василевская Т. Л.", french.Teacher);
        Assert.Equal(new TimeOnly(19, 0), french.End);
    }

    [Fact]
    public void Two_teachers_in_one_gym_teach_both_halves()
    {
        var halves = Lessons("ПО-1", "2026-12-07").Where(l => l.Number == 7).ToList();

        Assert.Equal(2, halves.Count);
        Assert.All(halves, l => Assert.Equal("Воротынский Н. И., Шурман Е. В.", l.Teacher));
        Assert.All(halves, l => Assert.Equal("с/з", l.Room));
    }

    [Fact]
    public void Hour_0_starts_at_8()
    {
        // ЭР-152 has a class in hour 0, so its hours come as an array, not an object.
        var lesson = Assert.Single(Lessons("ЭР-152", "2026-12-07"), l => l.Number == 0 && l.Audience is null);

        Assert.Equal("Математика", lesson.Subject);
        Assert.Equal(new TimeOnly(8, 0), lesson.Start);
        Assert.Equal(new TimeOnly(8, 45), lesson.End);
        Assert.Equal("Полынский В. А.", lesson.Teacher);
    }

    [Fact]
    public void A_whole_group_class_and_a_half_at_once_is_a_warning()
    {
        // ЭР-152, hour 0: mathematics for the whole group and German for its first half.
        var warning = Assert.Single(Parse().Warnings);

        Assert.Contains("ЭР-152 2026-12-07 hour 0", warning);
    }

    [Fact]
    public void Saturday_has_its_own_bells()
    {
        // After hour 4 the Saturday bells differ: hour 5 at 13:00, not 13:30.
        var physics = Assert.Single(Lessons("ЭУ-4", "2026-11-28"), l => l.Number == 5);

        Assert.Equal("Физика", physics.Subject);
        Assert.Equal(new TimeOnly(13, 0), physics.Start);
        Assert.Equal(new TimeOnly(14, 40), physics.End);
        Assert.Equal("Суббота", Parse().Published.Single(p => p.Date == new DateOnly(2026, 11, 28)).Bells);
    }

    [Fact]
    public void A_group_not_listed_on_its_departments_day_has_no_classes()
    {
        // Saturday: five groups of «ССО» have classes, the rest of it none.
        Assert.Empty(Lessons("ПА-1", "2026-11-28"));
        Assert.NotEmpty(Lessons("ПА-4", "2026-11-28"));
    }

    [Fact]
    public void A_department_not_published_gets_no_days()
    {
        // Wednesday has «ПТО» only: «ССО» is not published yet, and its days are unknown, not empty.
        var parsed = Parse();

        Assert.Equal(["ПТО"], parsed.Published.Single(p => p.Date == new DateOnly(2026, 12, 9)).Areas);
        Assert.DoesNotContain(parsed.Days, d => d.Group == "ПА-1" && d.Date == new DateOnly(2026, 12, 9));
        Assert.Contains(parsed.Days, d => d.Group == "ЭР-152" && d.Date == new DateOnly(2026, 12, 9));
        Assert.DoesNotContain(parsed.Days, d => d.Date == new DateOnly(2026, 12, 6));
    }

    [Fact]
    public void Reads_the_groups()
    {
        var groups = Parse().Groups.ToDictionary(g => g.Name);

        Assert.Equal(new Group(43, "ПА-1", "9ПА-1", "ССО", 4, StudyForm.FullTime), groups["ПА-1"]);
        Assert.Equal(StudyForm.PartTime, groups["ЭСз-1"].StudyForm);
        Assert.Equal("ПТО", groups["ЭР-152"].Area);
    }

    [Fact]
    public void Leaves_out_the_days_before_the_start()
    {
        var parsed = Parser.Parse(Snapshot.Read(Fixture.Responses()), new DateOnly(2026, 12, 1));

        Assert.All(parsed.Days, d => Assert.True(d.Date >= new DateOnly(2026, 12, 1)));
        Assert.DoesNotContain(parsed.Published, p => p.Date == new DateOnly(2026, 11, 28));
    }

    private static IEnumerable<Lesson> Lessons(string group, string date) =>
        Parse().Days.Single(d => d.Group == group && d.Date == DateOnly.Parse(date)).Lessons;

    private static DateOnly[] Dates(params string[] dates) => dates.Select(DateOnly.Parse).ToArray();

    /// <summary>The fixtures, past included.</summary>
    internal static ParsedSchedule Parse() => Parser.Parse(Snapshot.Read(Fixture.Responses()));
}
