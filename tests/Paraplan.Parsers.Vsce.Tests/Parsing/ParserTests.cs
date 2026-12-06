using Paraplan.Parsers.Vsce.Api;
using Paraplan.Parsers.Vsce.Parsing;

namespace Paraplan.Parsers.Vsce.Tests.Parsing;

/// <summary>How a day's hours become classes, on days written here.</summary>
public class ParserTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    [Fact]
    public void Hours_in_a_row_with_the_same_class_are_one_class()
    {
        var parsed = Parse(Day(Group("ПА-1", (1, 0, Class("Физика", "4.5")), (2, 0, Class("Физика", "4.5")), (3, 0, Class("Физика", "4.5")))));

        var lesson = Assert.Single(Lessons(parsed));
        Assert.Equal((1, 3), (lesson.Number, lesson.Hours));
        Assert.Equal((new TimeOnly(9, 0), new TimeOnly(11, 35)), (lesson.Start, lesson.End));
    }

    [Fact]
    public void Another_room_a_gap_or_another_subject_starts_a_new_class()
    {
        var parsed = Parse(Day(Group("ПА-1",
            (1, 0, Class("Физика", "4.5")),
            (2, 0, Class("Физика", "4.6")),
            (4, 0, Class("Физика", "4.6")),
            (5, 0, Class("Химия", "4.6")))));

        Assert.Equal([1, 2, 4, 5], Lessons(parsed).Select(l => l.Number));
        Assert.All(Lessons(parsed), l => Assert.Equal(1, l.Hours));
    }

    [Fact]
    public void Each_half_is_merged_on_its_own()
    {
        // The first half has two hours of physics; the second, physics then chemistry.
        var parsed = Parse(Day(Group("ПА-1",
            (1, 1, Class("Физика", "4.5")), (1, 2, Class("Физика", "4.6")),
            (2, 1, Class("Физика", "4.5")), (2, 2, Class("Химия", "4.6")))));

        var lessons = Lessons(parsed).ToList();
        Assert.Equal(2, Assert.Single(lessons, l => l.Audience == "подгр. 1").Hours);
        Assert.Equal(["Физика", "Химия"], lessons.Where(l => l.Audience == "подгр. 2").Select(l => l.Subject));
        Assert.Empty(parsed.Warnings);
    }

    [Fact]
    public void Teachers_are_matched_by_group_and_hour()
    {
        var day = Day(
            Group("ПА-1", (1, 0, Class("Физика", "4.5"))),
            Lecturer("Прохорова А.В.", (1, "ПА-1", "4.5")));

        Assert.Equal("Прохорова А. В.", Assert.Single(Lessons(Parse(day))).Teacher);
    }

    [Fact]
    public void A_section_teacher_is_matched_by_hour_and_room()
    {
        // «Н-2-2026» is no group: a section that takes the first half of ПА-1 among others.
        var day = Day(
            Group("ПА-1", (9, 1, Class("Ин.язык (нем)", "2.18")), (9, 2, Class("Ин.язык (франц.)", "2.19"))),
            Lecturer("Зверкова И.В.", (9, "Н-2-2026", "2.18"), (9, "Н-2-2026", "2.18")),
            Lecturer("Василевская Т.Л.", (9, "Ф-2-2026", "2.19")));

        var lessons = Lessons(Parse(day)).ToDictionary(l => l.Audience!);
        Assert.Equal("Зверкова И. В.", lessons["подгр. 1"].Teacher);
        Assert.Equal("Василевская Т. Л.", lessons["подгр. 2"].Teacher);
    }

    [Fact]
    public void A_class_nobody_is_listed_for_has_no_teacher()
    {
        var parsed = Parse(Day(Group("ПА-1", (1, 0, Class("Кураторский час", "1.17")))));

        Assert.Null(Assert.Single(Lessons(parsed)).Teacher);
        Assert.Empty(parsed.Warnings);
    }

    [Fact]
    public void Classes_past_the_bells_are_kept_without_a_time()
    {
        // 2 and 13 October 2026: the bells «Пара 1 час» stop at hour 8, and some groups have classes in hours 9 and 10.
        var parsed = Parse(Day(Group("ПА-1",
            (12, 0, Class("Физика", "4.5")), (13, 0, Class("Физика", "4.5")), (14, 0, Class("Физика", "4.5")))));

        Assert.Empty(parsed.Problems);
        Assert.Contains("hours 13, 14 past the day's bells «Основное», which have 13 hours", Assert.Single(parsed.Warnings));
        var lesson = Assert.Single(Lessons(parsed));
        Assert.Equal((12, 3), (lesson.Number, lesson.Hours));
        Assert.Equal(new TimeOnly(20, 5), lesson.Start);
        Assert.Null(lesson.End);
    }

    [Fact]
    public void A_response_for_another_date_is_a_problem()
    {
        var snapshot = Snapshot.Read(new Dictionary<string, string>
        {
            ["2026-12-08"] = """{"date":"2026-12-07","bells":{"name":"Основное","hours":[]},"areas":[]}""",
        });

        Assert.Contains(snapshot.Problems, p => p.Contains("is for 2026-12-07"));
    }

    [Fact]
    public void An_api_error_is_a_problem_and_no_schedule_is_not()
    {
        var snapshot = Snapshot.Read(new Dictionary<string, string>
        {
            ["2026-12-06"] = """{"code":0,"message":"Расписание не найдено"}""",
            ["2026-12-07"] = """{"code":-6,"message":"Пользователь с данным ключом API не найден"}""",
            ["2026-12-08"] = "<html>",
        });

        Assert.Equal([new DateOnly(2026, 12, 6)], snapshot.Unpublished);
        Assert.Equal(2, snapshot.Problems.Count);
        Assert.Contains(snapshot.Problems, p => p.StartsWith("2026-12-07: the API answered") && p.Contains("code -6"));
        Assert.Contains(snapshot.Problems, p => p.StartsWith("2026-12-08: not the JSON expected"));
    }

    [Fact]
    public void No_schedule_for_any_day_is_a_warning_only()
    {
        var parsed = Parser.Parse(Snapshot.Read(new Dictionary<string, string>
        {
            ["2026-12-27"] = """{"code":0,"message":"Расписание не найдено"}""",
        }));

        Assert.Empty(parsed.Problems);
        Assert.Contains("No day has a schedule", Assert.Single(parsed.Warnings));
    }

    [Fact]
    public void A_day_without_bells_is_a_problem()
    {
        var parsed = Parse(Day(Group("ПА-1", (1, 0, Class("Физика", "4.5")))) with { Bells = null });

        Assert.Contains(parsed.Problems, p => p.Contains("no bell times"));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "подгр. 1")]
    [InlineData(3, "подгр. 3")]
    public void Subgroup_becomes_the_audience(int subgroup, string? audience) =>
        Assert.Equal(audience, Parser.Audience(subgroup));

    [Theory]
    [InlineData("Консультация", LessonType.Consultation)]
    [InlineData("Кв. экзамен", LessonType.Exam)]
    [InlineData("Математика", null)]
    [InlineData("Практика Т", null)]
    public void Only_names_that_are_a_type_get_one(string name, LessonType? type) =>
        Assert.Equal(type, LessonTypes.Parse(name));

    private static ParsedSchedule Parse(ApiDay day) =>
        Parser.Parse(new Snapshot(new Dictionary<DateOnly, ApiDay> { [day.Date] = day }, new HashSet<DateOnly>(), []));

    private static IEnumerable<Lesson> Lessons(ParsedSchedule parsed) => parsed.Days.SelectMany(d => d.Lessons);

    /// <summary>A Monday of one department with the usual bells: hour 0 at 08:00, hour 1 at 09:00 and so on.</summary>
    private static ApiDay Day(ApiGroup group, params ApiLecturer[] lecturers) => new()
    {
        Date = Monday,
        Bells = new ApiBells
        {
            Name = "Основное",
            Hours = new (int, int, int, int)[]
            {
                (8, 0, 8, 45), (9, 0, 9, 45), (9, 55, 10, 40), (10, 50, 11, 35), (11, 45, 12, 30), (13, 30, 14, 15),
                (14, 25, 15, 10), (15, 20, 16, 5), (16, 15, 17, 0), (17, 20, 18, 5), (18, 15, 19, 0), (19, 10, 19, 55),
                (20, 5, 20, 50),
            }.Select(b => new ApiBell { Start = new TimeOnly(b.Item1, b.Item2), End = new TimeOnly(b.Item3, b.Item4) }).ToList(),
        },
        Areas = [new ApiArea { Area = new ApiItem { Value = "1", Name = "ССО" }, Groups = [group], Lecturers = lecturers }],
    };

    private static ApiGroup Group(string name, params (int Hour, int Subgroup, ApiClass Class)[] classes) => new()
    {
        Group = new ApiItem { Value = "43", Name = name, Fullname = "9" + name },
        Course = 4,
        Hours = classes
            .GroupBy(c => c.Hour)
            .ToDictionary(h => h.Key, h => h.ToDictionary(c => c.Subgroup, c => c.Class)),
    };

    private static ApiClass Class(string subject, string room) =>
        new() { Occupation = subject, Room = new ApiItem { Value = "id " + room, Name = room } };

    private static ApiLecturer Lecturer(string name, params (int Hour, string Group, string Room)[] hours) => new()
    {
        Lecturer = new ApiItem { Value = name, Name = name },
        Hours = hours
            .GroupBy(h => h.Hour)
            .ToDictionary(
                h => h.Key,
                h => (IReadOnlyList<ApiLecturerHour>)h.Select(e => new ApiLecturerHour
                {
                    Group = e.Group,
                    Room = new ApiItem { Value = "id " + e.Room, Name = e.Room },
                }).ToList()),
    };
}
