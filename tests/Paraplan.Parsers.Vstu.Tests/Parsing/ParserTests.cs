using Paraplan.Parsers.Vstu.Api;
using Paraplan.Parsers.Vstu.Parsing;

namespace Paraplan.Parsers.Vstu.Tests.Parsing;

/// <summary>How rules become classes on dates, on rules written here. The week is the one in the fixtures.</summary>
public class ParserTests
{
    // Sunday, 6 December 2026, the 2nd week: 7 December starts the 3rd, 21 December the 1st.
    private static readonly WeekCycle Week = new(new DateOnly(2026, 12, 6), 2);

    [Fact]
    public void A_rule_for_every_week_falls_on_its_day_every_week()
    {
        var thursdays = Parser.DatesOf(Rule(day: 3, from: "2026-12-01", to: "2026-12-31"), Week);
        Assert.Equal(Dates("2026-12-03", "2026-12-10", "2026-12-17", "2026-12-24", "2026-12-31"), thursdays);
    }

    [Fact]
    public void A_numerator_rule_falls_on_the_1st_and_3rd_weeks() =>
        Assert.Equal(
            Dates("2026-12-07", "2026-12-21"),
            Parser.DatesOf(Rule(day: 0, week: "Числитель", from: "2026-11-30", to: "2026-12-27"), Week));

    [Fact]
    public void A_denominator_rule_falls_on_the_2nd_and_4th_weeks() =>
        Assert.Equal(
            Dates("2026-11-30", "2026-12-14"),
            Parser.DatesOf(Rule(day: 0, week: "Знаменатель", from: "2026-11-30", to: "2026-12-27"), Week));

    [Fact]
    public void A_rule_for_one_week_of_the_cycle_falls_on_that_week_only() =>
        Assert.Equal(
            Dates("2026-12-07"),
            Parser.DatesOf(Rule(day: 0, week: "Третья", from: "2026-11-30", to: "2026-12-27"), Week));

    [Fact]
    public void A_one_day_rule_falls_on_its_day()
    {
        // Part-time groups: start and end on the same date, and the week named too.
        var parsed = Parse(Rule(day: 2, week: "Числитель", from: "2026-12-23"));

        Assert.Empty(parsed.Problems);
        Assert.Equal(new DateOnly(2026, 12, 23), Assert.Single(Lessons(parsed)).Date);
    }

    [Fact]
    public void A_rule_that_falls_on_no_date_is_a_warning()
    {
        // Monday classes from a Tuesday to a Wednesday: a slip on the site, not a change of the API.
        var parsed = Parse(
            Rule(id: 1, day: 0, from: "2026-12-08", to: "2026-12-09"),
            Rule(id: 2, day: 1, from: "2026-12-08", subject: "Химия"));

        Assert.Empty(parsed.Problems);
        Assert.Contains(parsed.Warnings, w => w.Contains("rule 1") && w.Contains("falls on no date"));
        Assert.Equal("Химия", Assert.Single(Lessons(parsed)).Subject);
    }

    [Fact]
    public void A_rule_that_ends_before_it_starts_is_a_warning()
    {
        // ДСУин-4 on the site: an exam from 26 to 22 December.
        var parsed = Parse(
            Rule(id: 1, day: 5, from: "2026-12-26", to: "2026-12-22", type: "Экзамен"),
            Rule(id: 2, day: 0, from: "2026-12-07"));

        Assert.Empty(parsed.Problems);
        Assert.Contains(parsed.Warnings, w => w.Contains("rule 1") && w.Contains("before it starts"));
        Assert.Single(Lessons(parsed));
    }

    [Fact]
    public void A_one_day_rule_in_a_week_it_excludes_now_and_then_is_a_warning()
    {
        // Ten one-day numerator rules on numerator Mondays, and one denominator rule on a numerator Monday.
        var right = Enumerable.Range(1, 7).Select(n => Rule(id: n, day: 0, number: n, week: "Числитель", from: "2026-12-07"))
            .Concat(Enumerable.Range(1, 3).Select(n => Rule(id: 10 + n, day: 0, number: n, week: "Числитель", from: "2026-12-21")));
        var wrong = Rule(id: 99, day: 0, number: 1, week: "Знаменатель", from: "2026-12-07", subject: "Химия");

        var parsed = Parse([.. right, wrong]);

        Assert.Empty(parsed.Problems);
        Assert.Contains(parsed.Warnings, w => w.Contains("rule 99"));
        Assert.Equal(10, Lessons(parsed).Count);
    }

    [Fact]
    public void Many_one_day_rules_in_weeks_they_exclude_mean_a_miscounted_cycle()
    {
        // 7 December is in the 3rd week, a numerator one: a denominator rule cannot be on it.
        var parsed = Parse(Rule(day: 0, week: "Знаменатель", from: "2026-12-07"));

        Assert.Contains(parsed.Problems, p => p.Contains("week cycle is likely miscounted"));
        Assert.Empty(Lessons(parsed));
    }

    [Fact]
    public void Rules_for_one_class_with_two_teachers_become_one_class()
    {
        var parsed = Parse(
            Rule(id: 1, day: 0, from: "2026-12-07", teacher: "Иванов И. И.", room: "101"),
            Rule(id: 2, day: 0, from: "2026-12-07", teacher: "Петров П.П.", room: "102"));

        var lesson = Assert.Single(Lessons(parsed));
        Assert.Equal("Иванов И. И., Петров П. П.", lesson.Teacher);
        Assert.Equal("101, 102", lesson.Room);
        Assert.Equal(new long[] { 1, 2 }, lesson.Ids);
        Assert.Empty(parsed.Warnings);
    }

    [Fact]
    public void Language_sections_under_different_discipline_ids_are_one_class()
    {
        // Иэ-2: «Иностранный язык» with three teachers at once, under two discipline ids.
        var parsed = Parse(
            Rule(id: 1, day: 0, from: "2026-12-07", subject: "Иностранный язык", type: "Практическая работа", teacher: "Измайлович О. В.", room: "5-108") with { DisciplineId = 122 },
            Rule(id: 2, day: 0, from: "2026-12-07", subject: "Иностранный язык", type: "Практическая работа", teacher: "Колдуненко И. В.", room: "5-104") with { DisciplineId = 2610 },
            Rule(id: 3, day: 0, from: "2026-12-07", subject: "Иностранный язык", type: "Практическая работа", teacher: "Степанов Д. А.", room: "5-400") with { DisciplineId = 2610 });

        var lesson = Assert.Single(Lessons(parsed));
        Assert.Equal("Измайлович О. В., Колдуненко И. В., Степанов Д. А.", lesson.Teacher);
        Assert.Equal("5-108, 5-104, 5-400", lesson.Room);
        Assert.Empty(parsed.Warnings);
    }

    [Fact]
    public void Subgroups_have_classes_of_their_own()
    {
        var parsed = Parse(
            Rule(id: 1, day: 0, from: "2026-12-07", type: "Лабораторная работа", subGroup: "1", room: "148а"),
            Rule(id: 2, day: 0, from: "2026-12-07", type: "Лабораторная работа", subGroup: "2", room: "132"));

        Assert.Equal(new string?[] { "подгр. 1", "подгр. 2" }, Lessons(parsed).Select(l => l.Audience));
        Assert.Empty(parsed.Warnings);
    }

    [Theory]
    [InlineData("Все", null)]
    [InlineData("1", "подгр. 1")]
    [InlineData("3", "подгр. 3")]
    [InlineData("Швейники", "Швейники")]
    [InlineData("Швейники 2", "Швейники 2")]
    public void Tells_who_a_class_is_for(string subGroup, string? audience) =>
        Assert.Equal(audience, Parser.Audience(subGroup));

    [Fact]
    public void Two_classes_at_once_for_the_same_students_are_a_warning()
    {
        var parsed = Parse(
            Rule(id: 1, day: 0, from: "2026-12-07", subject: "Физика"),
            Rule(id: 2, day: 0, from: "2026-12-07", subject: "Химия", subGroup: "1"));

        Assert.Equal(2, Lessons(parsed).Count);
        Assert.Contains(parsed.Warnings, w => w.Contains("at the same time"));
        Assert.Empty(parsed.Problems);
    }

    [Fact]
    public void Gives_every_day_from_the_first_rule_to_the_last()
    {
        var parsed = Parse(
            Rule(id: 1, day: 0, week: "Числитель", from: "2026-12-07"),
            Rule(id: 2, day: 2, week: "Числитель", from: "2026-12-09"));

        Assert.Equal(Dates("2026-12-07", "2026-12-08", "2026-12-09"), parsed.Days.Select(d => d.Date));
        Assert.Empty(parsed.Days[1].Lessons); // No classes on Tuesday.
    }

    [Fact]
    public void Starts_the_output_from_the_given_day()
    {
        var parsed = Parse(
            from: new DateOnly(2026, 12, 8),
            Rule(id: 1, day: 0, week: "Числитель", from: "2026-12-07"),
            Rule(id: 2, day: 2, week: "Числитель", from: "2026-12-09"));

        Assert.Equal(Dates("2026-12-08", "2026-12-09"), parsed.Days.Select(d => d.Date));
        Assert.Single(Lessons(parsed));
    }

    [Fact]
    public void Takes_the_session_too_and_a_rule_in_both_once()
    {
        var shared = Rule(id: 1, day: 0, from: "2026-12-07");
        var exam = Rule(id: 2, day: 3, from: "2026-12-10", type: "Экзамен");

        var parsed = Parser.Parse(SnapshotOf([shared], session: [shared, exam]));

        Assert.Equal(new LessonType?[] { LessonType.Lecture, LessonType.Exam }, Lessons(parsed).Select(l => l.Type));
        Assert.Empty(parsed.Warnings);
    }

    [Theory]
    [InlineData("Лекция", LessonType.Lecture)]
    [InlineData("Практическая работа", LessonType.Practice)]
    [InlineData("Семинар", LessonType.Practice)]
    [InlineData("Лабораторная работа", LessonType.Lab)]
    [InlineData("Зачёт", LessonType.Credit)]
    [InlineData("Дифференцированный зачёт", LessonType.Credit)]
    [InlineData("Экзамен", LessonType.Exam)]
    [InlineData("Экзаменационный просмотр", LessonType.Exam)]
    [InlineData("Консультация", LessonType.Consultation)]
    [InlineData("Консультация. Экзамен", LessonType.Consultation)]
    public void Knows_the_class_types(string name, LessonType type) =>
        Assert.Equal<LessonType?>(type, LessonTypes.Parse(name));

    [Fact]
    public void An_unknown_class_type_is_a_problem()
    {
        var parsed = Parse(Rule(day: 0, from: "2026-12-07", type: "Коллоквиум"));

        Assert.Null(Assert.Single(Lessons(parsed)).Type);
        Assert.Contains(parsed.Problems, p => p.Contains("«Коллоквиум»"));
    }

    [Theory]
    [InlineData("Пятая", "week type")]
    public void An_unknown_week_type_is_a_problem(string weekType, string expected)
    {
        var parsed = Parse(Rule(day: 0, week: weekType, from: "2026-12-07"));

        Assert.Contains(parsed.Problems, p => p.Contains(expected));
        Assert.Empty(Lessons(parsed));
    }

    [Fact]
    public void An_unknown_class_number_is_a_problem()
    {
        var parsed = Parse(Rule(day: 0, number: 9, from: "2026-12-07"));

        Assert.Contains(parsed.Problems, p => p.Contains("class number 9"));
        Assert.Empty(Lessons(parsed));
    }

    [Fact]
    public void A_listed_group_without_a_schedule_is_a_problem()
    {
        var snapshot = SnapshotOf([]) with { Schedules = new Dictionary<int, IReadOnlyList<ApiLesson>>() };

        Assert.Contains(Parser.Parse(snapshot).Problems, p => p.Contains("no schedule"));
    }

    [Fact]
    public void Without_the_current_week_there_are_no_dates()
    {
        var snapshot = SnapshotOf([Rule(day: 0, from: "2026-12-07")]) with
        {
            Week = new ApiWeek { NumberOfWeek = "7", Date = new DateOnly(2026, 12, 6) },
        };

        var parsed = Parser.Parse(snapshot);

        Assert.Contains(parsed.Problems, p => p.Contains("week number «7»"));
        Assert.Empty(parsed.Days);
    }

    [Fact]
    public void Takes_the_study_form_from_the_faculty_type()
    {
        var snapshot = SnapshotOf([Rule(day: 0, from: "2026-12-07")]) with
        {
            Lists = new Dictionary<GroupList, IReadOnlyList<ApiGroup>>
            {
                [GroupList.Master] = [new ApiGroup { Id = Group, Name = "М-1", FacultyType = "CORRESPONDENCE" }],
            },
        };

        Assert.Equal(StudyForm.PartTime, Assert.Single(Parser.Parse(snapshot).Groups).StudyForm);
    }

    private const int Group = 1;

    private static ParsedSchedule Parse(params ApiLesson[] rules) => Parser.Parse(SnapshotOf(rules));

    private static ParsedSchedule Parse(DateOnly from, params ApiLesson[] rules) => Parser.Parse(SnapshotOf(rules), from);

    private static List<Lesson> Lessons(ParsedSchedule parsed) => parsed.Days.SelectMany(d => d.Lessons).ToList();

    private static Snapshot SnapshotOf(IReadOnlyList<ApiLesson> schedule, IReadOnlyList<ApiLesson>? session = null) => new(
        new ApiWeek { NumberOfWeek = Week.Number.ToString(), NameOfWeek = "Знаменатель", Date = Week.Date },
        new Dictionary<GroupList, IReadOnlyList<ApiGroup>>
        {
            [GroupList.Daytime] = [new ApiGroup { Id = Group, Name = "Т-1", FacultyType = "DAYTIME" }],
        },
        new Dictionary<int, IReadOnlyList<ApiLesson>> { [Group] = schedule },
        new Dictionary<int, IReadOnlyList<ApiLesson>> { [Group] = session ?? Array.Empty<ApiLesson>() },
        []);

    /// <param name="to">The last day; the same as <paramref name="from"/> when not given, as for part-time groups.</param>
    private static ApiLesson Rule(
        int day,
        string from,
        string? to = null,
        long id = 1,
        int number = 1,
        string week = "Всегда",
        string subject = "Физика",
        string type = "Лекция",
        string subGroup = "Все",
        string teacher = "Иванов И. И.",
        string room = "101") => new()
    {
        Id = id,
        Group = new ApiGroup { Id = Group, Name = "Т-1" },
        LessonDay = day,
        LessonNumber = number,
        WeekType = week,
        StartDate = DateOnly.Parse(from),
        EndDate = DateOnly.Parse(to ?? from),
        DisciplineId = 1,
        DisciplineName = subject,
        TypeClassName = type,
        SubGroup = subGroup,
        Teacher = new ApiTeacher { Id = 1, FullName = teacher },
        Location = room,
        Frame = 1,
        Status = "ACTIVE",
    };

    private static DateOnly[] Dates(params string[] dates) => dates.Select(DateOnly.Parse).ToArray();
}
