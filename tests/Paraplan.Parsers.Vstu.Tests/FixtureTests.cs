using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu.Tests;

/// <summary>Facts about real responses that the parse has to get right, checked against the site's own page.</summary>
public class FixtureTests
{
    [Fact]
    public void Reads_every_response()
    {
        var snapshot = Snapshot.Read(Fixture.Responses());

        Assert.Empty(snapshot.Problems);
        Assert.Equal<DateOnly?>(new DateOnly(2026, 12, 6), snapshot.Week?.Date);
        Assert.Equal(77, snapshot.Lists[GroupList.Daytime].Count);
        Assert.Equal(13, snapshot.Lists[GroupList.Correspondence].Count);
        Assert.Equal(8, snapshot.Lists[GroupList.Master].Count);
        Assert.Empty(snapshot.Lists[GroupList.Retraining]);
        Assert.Equal(new[] { 338, 9347, 9408 }, snapshot.Schedules.Keys.Order());
        Assert.Empty(snapshot.Sessions[338]); // The full-time session is not published yet.
    }

    [Fact]
    public void Parses_the_fixtures_without_problems() =>
        Assert.Empty(Parse().Problems);

    [Fact]
    public void A_full_time_group_has_every_day_of_its_semester()
    {
        var days = Parse().Days.Where(d => d.Group == "Ит-13").ToList();

        Assert.Equal(new DateOnly(2026, 9, 3), days[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 27), days[^1].Date);
        Assert.Equal(116, days.Count);
    }

    [Fact]
    public void Subgroups_of_a_full_time_group_have_labs_of_their_own()
    {
        // Thursday, 3 December, class 4: subgroup 1 with Науменко in 148а, subgroup 2 in 132.
        var labs = Lessons("Ит-13", "2026-12-03").Where(l => l.Number == 4).ToList();

        Assert.Equal(2, labs.Count);
        Assert.All(labs, l => Assert.Equal("Основы автоматизации конструирования", l.Subject));
        Assert.All(labs, l => Assert.Equal<LessonType?>(LessonType.Lab, l.Type));
        Assert.Equal(new TimeOnly(14, 0), labs[0].Start);

        var first = Assert.Single(labs, l => l.Audience == "подгр. 1");
        Assert.Equal("Науменко А. М.", first.Teacher);
        Assert.Equal("148а", first.Room);
        Assert.Equal("132", Assert.Single(labs, l => l.Audience == "подгр. 2").Room);
    }

    [Fact]
    public void Numerator_and_denominator_classes_take_turns()
    {
        // Monday, class 4: a practical class in the 2nd week (denominator), a lecture in the 3rd (numerator).
        var second = Assert.Single(Lessons("Ит-13", "2026-11-30"), l => l.Number == 4);
        var third = Assert.Single(Lessons("Ит-13", "2026-12-07"), l => l.Number == 4);

        Assert.Equal<LessonType?>(LessonType.Practice, second.Type);
        Assert.Equal<LessonType?>(LessonType.Lecture, third.Type);
        Assert.Equal("Автоматизация управления ресурсами предприятия", third.Subject);
        Assert.Equal("414", third.Room);
    }

    [Fact]
    public void A_part_time_class_is_on_its_date()
    {
        var lesson = Assert.Single(Lessons("ЗИт-4в", "2026-12-23"), l => l.Number == 4);

        Assert.Equal("Системы компьютерной графики", lesson.Subject);
        Assert.Equal<LessonType?>(LessonType.Lecture, lesson.Type);
        Assert.Equal("Полозков Ю. В.", lesson.Teacher);
        Assert.Equal("304", lesson.Room);
        Assert.Null(lesson.Audience);
    }

    [Fact]
    public void A_part_time_subgroup_has_its_own_lab()
    {
        var lab = Assert.Single(Lessons("ЗАтп-2", "2026-12-07"), l => l.Number == 3 && l.Audience == "подгр. 2");

        Assert.Equal("Физика", lab.Subject);
        Assert.Equal<LessonType?>(LessonType.Lab, lab.Type);
        Assert.Equal("Уколов С. А.", lab.Teacher);
        Assert.Equal("320", lab.Room);
    }

    [Fact]
    public void Part_time_groups_have_their_exams()
    {
        var types = Parse().Days.Where(d => d.Group == "ЗАтп-2").SelectMany(d => d.Lessons).Select(l => l.Type).Distinct().ToList();

        Assert.Contains<LessonType?>(LessonType.Exam, types);
        Assert.Contains<LessonType?>(LessonType.Credit, types);
        Assert.Contains<LessonType?>(LessonType.Consultation, types);
    }

    [Fact]
    public void Takes_the_study_form_from_the_list()
    {
        var groups = Parse().Groups.ToDictionary(g => g.Name);

        Assert.Equal(StudyForm.FullTime, groups["Ит-13"].StudyForm);
        Assert.Equal(StudyForm.PartTime, groups["ЗИт-4в"].StudyForm);
        Assert.Equal("Информационные системы и технологии", groups["Ит-13"].Specialty);
        Assert.Equal<int?>(4, groups["Ит-13"].Course);
    }

    private static IEnumerable<Lesson> Lessons(string group, string date) =>
        Parse().Days.Single(d => d.Group == group && d.Date == DateOnly.Parse(date)).Lessons;

    /// <summary>The fixtures, past included, with the group lists cut down to the groups that have a fixture.</summary>
    internal static ParsedSchedule Parse() => Parser.Parse(WithFixtureGroups(Snapshot.Read(Fixture.Responses())));

    internal static Snapshot WithFixtureGroups(Snapshot snapshot) => snapshot with
    {
        Lists = snapshot.Lists.ToDictionary(
            l => l.Key,
            l => (IReadOnlyList<ApiGroup>)l.Value.Where(g => snapshot.Schedules.ContainsKey(g.Id)).ToList()),
    };
}
