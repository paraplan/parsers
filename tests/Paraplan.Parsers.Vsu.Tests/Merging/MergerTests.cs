using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Merging;

public class MergerTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 30, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Weekly_change_beats_monthly_schedule()
    {
        // Real files of 23Пс1з: a schedule for 16.11–10.12 and a change for the week of 30.11–05.12.
        var month = Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-month", Monday);
        var change = Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-week-change", Monday);

        var merged = Merger.Merge([month, change]);

        // 3 December: the change moves in a credit test for three classes in a row.
        var december3 = merged.Days.Single(d => d.Group == "23Пс1з" && d.Date == new DateOnly(2026, 12, 3));
        Assert.Equal(change.File.Url, december3.Source);
        Assert.Equal(new[] { 5, 6, 7 }, december3.Lessons.Select(l => l.Number));
        Assert.All(december3.Lessons, l => Assert.Equal("Гендерная психология", l.Subject));

        // Outside the week the monthly schedule still applies.
        Assert.Equal(month.File.Url, merged.Days.Single(d => d.Group == "23Пс1з" && d.Date == new DateOnly(2026, 11, 17)).Source);

        Assert.Contains(merged.Decisions, d => d is DayChoice { Reason: DayChoiceReason.NarrowerPeriod } choice && choice.Groups.Contains("23Пс1з"));
    }

    [Fact]
    public void Identical_files_merge_into_one_schedule()
    {
        // The Faculty of Pedagogy uploads the same part-time export under several names.
        var general = Timetable("pedagogicheskij-part-time-general", Monday);
        var named = Timetable("pedagogicheskij-part-time-23do2z", Monday.AddMinutes(1));

        var merged = Merger.Merge([general, named]);
        var alone = Merger.Merge([general]);

        Assert.Equal(alone.Days.Count, merged.Days.Count);
        Assert.Equal(alone.Days.Sum(d => d.Lessons.Count), merged.Days.Sum(d => d.Lessons.Count));
        Assert.Contains(merged.Decisions, d => d is DayChoice { Reason: DayChoiceReason.Identical });
    }

    [Fact]
    public void Newer_version_wins_for_the_same_period()
    {
        var older = Synthetic("old.xlsx", Monday, Lesson("Педагогика"));
        var newer = Synthetic("new.xlsx", Monday.AddDays(2), Lesson("Психология"));

        var day = Merger.Merge([older, newer]).Days.Single(d => d.Date == Day);

        Assert.Equal("Психология", Assert.Single(day.Lessons).Subject);
    }

    [Fact]
    public void Flags_files_it_cannot_tell_apart()
    {
        var first = Synthetic("first.xlsx", Monday, Lesson("Педагогика"));
        var second = Synthetic("second.xlsx", Monday.AddMinutes(5), Lesson("Психология"));

        Assert.Contains(Merger.Merge([first, second]).Decisions, d => d is DayChoice { IsAmbiguous: true });
    }

    [Fact]
    public void Says_when_an_archived_version_stands_in()
    {
        // The download failed, so the pipeline passed the version from the last run.
        var file = Synthetic("week.xlsx", Monday, Lesson("Педагогика")) with { FetchError = "HTTP 502" };

        var merged = Merger.Merge([file]);

        Assert.Single(merged.Days.Single(d => d.Date == Day).Lessons);
        Assert.Contains(merged.Decisions, d => d is ArchivedVersion { Error: "HTTP 502" } && d.Text.Contains("the version of 2026-11-30"));
    }

    [Fact]
    public void Day_without_classes_stays_empty()
    {
        var file = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));

        var tuesday = Merger.Merge([file]).Days.Single(d => d.Date == Day.AddDays(1));

        Assert.Empty(tuesday.Lessons);
    }

    [Fact]
    public void Drops_session_entry_that_is_already_a_class()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Криминология", LessonType.Exam));
        var exams = Session("exams.xlsx", Monday.AddDays(2), Entry("Криминология", ["26ДО1д_1", "26ДО1д_2"]));

        var merged = Merger.Merge([classes, exams]);

        Assert.Empty(merged.Sessions);
        Assert.Single(merged.Days.Single(d => d.Date == Day).Lessons);
        Assert.Contains(merged.Decisions, d => d is KeptInClasses { Count: 1 });
    }

    [Fact]
    public void Newer_session_schedules_move_exams_and_credit_tests()
    {
        // Real files of the Faculty of Law. The class schedules (October) still have the old session of 23Пр2з:
        // the credit test in sports law on 21.12, the consultation on 24.12 and the exam in private international
        // law on 28.12. The session schedules (1 December) swap them: the exam on 19.12, the credit test on 28.12.
        var week21 = Timetable("yuridicheskij-part-time-from-21-12", Minsk(2026, 10, 27, 13, 56));
        var week28 = Timetable("yuridicheskij-part-time-from-28-12", Minsk(2026, 10, 16, 15, 18));
        var credits = Assessments("yuridicheskij-part-time-credits-4", Minsk(2026, 12, 1, 15, 20));
        var exams = Assessments("yuridicheskij-part-time-exams-4", Minsk(2026, 12, 1, 15, 26));

        var merged = Merger.Merge([week21, week28, credits, exams]);

        var lessons = merged.Days.Where(d => d.Group == "23Пр2з").SelectMany(d => d.Lessons).ToList();
        Assert.DoesNotContain(lessons, l => l.Subject == "Спортивное право" && l.Type == LessonType.Credit);
        Assert.DoesNotContain(lessons, l => l.Subject == "Международное частное право" && l.Type is LessonType.Exam or LessonType.Consultation);
        Assert.Contains(lessons, l => l.Subject == "Спортивное право" && l.Type == LessonType.Coursework); // Not a session entry.

        var sessions = merged.Sessions.Where(s => s.Assessment.Group == "23Пр2з").ToList();
        Assert.Contains(sessions, s => s.Assessment is { Subject: "Спортивное право", Date.Day: 28 });
        Assert.Contains(sessions, s => s.Assessment is { Subject: "Международное частное право", Date.Day: 19, IsConsultation: false });

        Assert.Contains(merged.Decisions, d =>
            d is Rescheduled { Group: "23Пр2з", Subject: "Спортивное право", Type: LessonType.Credit, Kind: AssessmentKind.Credit } moved &&
            moved.From.SequenceEqual([new DateOnly(2026, 12, 21)]) && moved.To.SequenceEqual([new DateOnly(2026, 12, 28)]));
        Assert.Contains(merged.Decisions, d => d.Text.StartsWith("23Пр2з: «Спортивное право» (Credit) moved from 2026-12-21 to 2026-12-28"));
    }

    [Fact]
    public void Foreign_students_of_a_group_get_a_group_of_their_own()
    {
        // Real master's files: the foreign students of Юриспруденция_ВЭД attend the group's classes,
        // but have Russian as a foreign language in place of some of them.
        var group = Timetable("magistratura-full-time-1", Minsk(2026, 11, 27, 15, 52));
        var foreign = Timetable("magistratura-full-time-1-foreign", Minsk(2026, 11, 27, 10, 45), "Расписание 1 курс ИнГр с 30.11");
        var monday = new DateOnly(2026, 11, 30);

        var merged = Merger.Merge([group, foreign]);

        var local = merged.Days.Single(d => d.Group == "Юриспруденция_ВЭД" && d.Date == monday);
        var foreigners = merged.Days.Single(d => d.Group == "Юриспруденция_ВЭД (ИнГр)" && d.Date == monday);
        Assert.DoesNotContain(local.Lessons, l => l.Subject == "Русский язык как иностранный");
        Assert.Contains(foreigners.Lessons, l => l.Subject == "Русский язык как иностранный");
        Assert.Contains(merged.Groups, g => g.Name == "ДошкОбразование_КНР"); // Only in the foreign file: keeps its name.
        Assert.DoesNotContain(merged.Decisions, d => d is DayChoice { Reason: not DayChoiceReason.Identical });
    }

    [Fact]
    public void Group_named_like_its_subgroups_gets_the_group_name()
    {
        // A real practice credit schedule calls the group «25РФ1д_2»; the class schedule has «25РФ1д»,
        // with subgroups «25РФ1д_2_1» and «25РФ1д_2_2».
        var practice = Assessments("fakultet-gumanitarnogo-znaniya-i-kommunikacij-practice-2rf", Monday);
        var classes = Synthetic("week.xlsx", Monday, Philology, Lesson("Педагогика") with { Group = "25РФ1д", Subgroups = Philology.Subgroups });

        var merged = Merger.Merge([classes, practice]);

        Assert.DoesNotContain(merged.Groups, g => g.Name == "25РФ1д_2");
        Assert.Contains(merged.Groups, g => g.Name == "25РФ1д" && g.Subgroups.SequenceEqual(Philology.Subgroups));
        Assert.Contains(merged.Groups, g => g.Name == "25РФ2д"); // Foreign students of the same specialty: a group of its own.
        Assert.Contains(merged.Sessions, s => s.Assessment is { Group: "25РФ1д", Subgroups: [] } && s.Assessment.Date == new DateOnly(2026, 11, 24));
        Assert.Contains(merged.Decisions, d => d is SubgroupNamedGroup { Name: "25РФ1д_2", Group: "25РФ1д" });
    }

    [Theory]
    [InlineData("25РФ1д_2", 2, "Белорусская филология")] // Another specialty.
    [InlineData("25РФ1д_2", 3, "Русская филология")] // Another course.
    [InlineData("25РФ1д_3", 2, "Русская филология")] // Not how the subgroups begin.
    public void Group_unlike_the_subgroups_keeps_its_name(string name, int course, string specialty)
    {
        var other = Philology with { Name = name, Course = course, Specialty = specialty, Subgroups = [] };
        var classes = Synthetic("week.xlsx", Monday, Philology, Lesson("Педагогика") with { Group = "25РФ1д", Subgroups = Philology.Subgroups });
        var credits = Synthetic("credits.xlsx", Monday, other, Lesson("Педагогика") with { Group = name, Subgroups = [] });

        var merged = Merger.Merge([classes, credits]);

        Assert.Contains(merged.Groups, g => g.Name == name);
        Assert.DoesNotContain(merged.Decisions, d => d is SubgroupNamedGroup);
    }

    [Fact]
    public void Group_listed_next_to_the_group_keeps_its_name()
    {
        var other = Philology with { Name = "25РФ1д_2", Subgroups = [] };
        var classes = Synthetic("week.xlsx", Monday, Philology, Lesson("Педагогика") with { Group = "25РФ1д", Subgroups = Philology.Subgroups });
        var both = Synthetic("both.xlsx", Monday, [Philology, other], Lesson("Педагогика") with { Group = "25РФ1д_2", Subgroups = [] });

        Assert.Contains(Merger.Merge([classes, both]).Groups, g => g.Name == "25РФ1д_2");
    }

    [Fact]
    public void Older_session_schedule_moves_nothing()
    {
        var classes = Synthetic("week.xlsx", Monday.AddDays(2), Lesson("Криминология", LessonType.Exam));
        var exams = Session("exams.xlsx", Monday, Entry("Криминология", ["26ДО1д_1", "26ДО1д_2"], Day.AddDays(3)));

        var merged = Merger.Merge([classes, exams]);

        Assert.Single(merged.Days.Single(d => d.Date == Day).Lessons);
        Assert.DoesNotContain(merged.Decisions, d => d is Rescheduled);
    }

    [Fact]
    public void Newer_class_schedule_wins_a_conflict()
    {
        var classes = Synthetic("week.xlsx", Monday.AddDays(2), Lesson("Международное частное право", LessonType.Exam));
        var exams = Session("exams.xlsx", Monday, Entry("Спортивное право", ["26ДО1д_1", "26ДО1д_2"]));

        var merged = Merger.Merge([classes, exams]);

        Assert.Empty(merged.Sessions);
        Assert.Contains(merged.Decisions, d => d is Clash { SessionSubject: "Спортивное право", Winner: ClashWinner.Class, IsAmbiguous: false });
    }

    [Fact]
    public void Newer_session_schedule_wins_a_conflict()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));
        var exams = Session("exams.xlsx", Monday.AddDays(2), Entry("Спортивное право", ["26ДО1д_1", "26ДО1д_2"]));

        var merged = Merger.Merge([classes, exams]);

        Assert.Single(merged.Sessions);
        Assert.Empty(merged.Days.Single(d => d.Date == Day).Lessons);
        Assert.Contains(merged.Decisions, d => d is Clash { Winner: ClashWinner.Session, IsAmbiguous: false });
    }

    [Fact]
    public void Flags_a_conflict_between_files_of_the_same_age()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));
        var exams = Session("exams.xlsx", Monday, Entry("Спортивное право", ["26ДО1д_1", "26ДО1д_2"]));

        Assert.Contains(Merger.Merge([classes, exams]).Decisions, d => d is Clash { Winner: ClashWinner.Class, IsAmbiguous: true });
    }

    [Fact]
    public void Keeps_session_entry_for_another_subgroup()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Иностранный язык", LessonType.Practice, ["26ДО1д_2"]));
        var exams = Session("exams.xlsx", Monday, Entry("Лыжный спорт", ["26ДО1д_1"]));

        Assert.Single(Merger.Merge([classes, exams]).Sessions);
    }

    [Fact]
    public void Keeps_one_copy_of_repeated_session_entries()
    {
        var first = Session("credits-1.xlsx", Monday, Entry("Арттерапия", ["26ДО1д_1"]));
        var second = Session("credits-2.xlsx", Monday, Entry("Арттерапия", ["26ДО1д_1"]));

        Assert.Single(Merger.Merge([first, second]).Sessions);
    }

    [Fact]
    public void Skips_the_past_when_asked()
    {
        var file = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));
        var exams = Session("exams.xlsx", Monday, Entry("Арттерапия", ["26ДО1д_1"]));

        var merged = Merger.Merge([file, exams], from: Day.AddDays(2));

        Assert.All(merged.Days, d => Assert.True(d.Date >= Day.AddDays(2)));
        Assert.Empty(merged.Sessions); // The entry is on Monday.
        Assert.Contains(merged.Decisions, d => d is PastSkipped);
    }

    // Helpers: one group, the week of 30.11–05.12.2026.

    private static readonly DateOnly Day = new(2026, 11, 30);
    private static readonly Group TestGroup = new("26ДО1д", StudyForm.FullTime, 1, "Дошкольное образование", ["26ДО1д_1", "26ДО1д_2"]);
    private static readonly Group Philology = new("25РФ1д", StudyForm.FullTime, 2, "Русская филология", ["25РФ1д_2_1", "25РФ1д_2_2"]);
    private static readonly Faculty Pedagogy = new("pedagogicheskij-fakultet", "Педагогический факультет");

    private static ParsedFile Timetable(string fixture, DateTimeOffset published, string? title = null) =>
        new(File(fixture + ".xlsx", ScheduleKind.Classes, title), fixture, published,
            TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture))), null, [], null);

    private static ParsedFile Synthetic(string name, DateTimeOffset published, params Lesson[] lessons) =>
        Synthetic(name, published, [TestGroup], lessons);

    private static ParsedFile Synthetic(string name, DateTimeOffset published, Group group, params Lesson[] lessons) =>
        Synthetic(name, published, [group], lessons);

    private static ParsedFile Synthetic(string name, DateTimeOffset published, IReadOnlyList<Group> groups, params Lesson[] lessons) =>
        new(File(name, ScheduleKind.Classes), name, published,
            new Timetable("Педагогический", StudyForm.FullTime, Day, Day.AddDays(5), groups, lessons), null, [], null);

    private static DateTimeOffset Minsk(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.FromHours(3));

    private static ParsedFile Assessments(string fixture, DateTimeOffset published) =>
        new(File(fixture + ".xlsx", ScheduleKind.Exams), fixture, published, null,
            AssessmentSheet.Parse(Sheet.Load(Fixture.Assessment(fixture))), [], null);

    private static ParsedFile Session(string name, DateTimeOffset published, params Assessment[] entries) =>
        new(File(name, ScheduleKind.Exams), name, published, null,
            new AssessmentSchedule("Педагогический", StudyForm.FullTime, AssessmentKind.Exam, "РАСПИСАНИЕ ЭКЗАМЕНОВ", [TestGroup], entries),
            [], null);

    private static Lesson Lesson(string subject, LessonType? type = LessonType.Lecture, IReadOnlyList<string>? subgroups = null) =>
        new("26ДО1д", subgroups ?? ["26ДО1д_1", "26ДО1д_2"], Day, 1, new TimeOnly(8, 0), new TimeOnly(9, 25),
            subject, type, "Слепцова Л. Ю.", "ауд. 210 (ПФ)");

    private static Assessment Entry(string subject, IReadOnlyList<string> subgroups, DateOnly? date = null) =>
        new("26ДО1д", subgroups, date ?? Day, new TimeOnly(8, 0), subject, false, ["Слепцова Л. Ю."], "ауд. 210 (ПФ)", null);

    private static ScheduleFile File(string name, ScheduleKind kind, string? title = null) =>
        new(Pedagogy, title ?? name, new Uri($"https://www.vsu.by/images/rasp/{name}"), kind);
}
