using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Parsing;

/// <remarks>Expected values were taken from the same files with an independent openpyxl script.</remarks>
public class AssessmentSheetTests
{
    [Theory]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-exams-1", AssessmentKind.Exam, 3, 26)]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-credits-1", AssessmentKind.Credit, 3, 24)]
    [InlineData("pedagogicheskij-credits-1", AssessmentKind.Credit, 5, 54)]
    [InlineData("yuridicheskij-part-time-credits-1", AssessmentKind.Credit, 2, 12)]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-credits-25rgf", AssessmentKind.Credit, 2, 2)]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-practice-2", AssessmentKind.Credit, 1, 1)]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-bf", AssessmentKind.Defense, 1, 3)]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-defenses", AssessmentKind.Defense, 4, 6)]
    [InlineData("obucheniya-inostrannykh-grazhdan-exams-1", AssessmentKind.Exam, 5, 10)]
    [InlineData("obucheniya-inostrannykh-grazhdan-exams-2", AssessmentKind.Exam, 5, 10)]
    [InlineData("obucheniya-inostrannykh-grazhdan-credits-2", AssessmentKind.Credit, 5, 31)]
    public void Reads_every_group_and_assessment(string fixture, AssessmentKind kind, int groups, int assessments)
    {
        var schedule = Parse(fixture);

        Assert.Equal(kind, schedule.Kind);
        Assert.Equal(groups, schedule.Groups.Count);
        Assert.Equal(assessments, schedule.Assessments.Count);
    }

    [Fact]
    public void Reads_exam_cell()
    {
        var schedule = Parse("sotsialnoj-pedagogiki-i-psikhologii-exams-1");
        var exam = schedule.Assessments[2];

        Assert.Equal("26Пс1д", exam.Group);
        Assert.Equal(new[] { "26Пс1д_1", "26Пс1д_2" }, exam.Subgroups);
        Assert.Equal(new DateOnly(2027, 1, 5), exam.Date);
        Assert.Equal(new TimeOnly(8, 0), exam.Start);
        Assert.Equal("Деятельность практического психолога", exam.Subject);
        Assert.False(exam.IsConsultation);
        Assert.Equal(new[] { "Каратерзи В. А." }, exam.Teachers);
        Assert.Equal("ауд. 13 (ФСП, ФФКиС)", exam.Room);
    }

    [Fact]
    public void Separates_consultations()
    {
        var schedule = Parse("sotsialnoj-pedagogiki-i-psikhologii-exams-1");
        var consultation = schedule.Assessments[0];

        Assert.True(consultation.IsConsultation);
        Assert.Equal("Деятельность практического психолога", consultation.Subject);
        Assert.Equal(new TimeOnly(14, 40), consultation.Start);
        Assert.Equal(13, schedule.Assessments.Count(a => a.IsConsultation));
    }

    [Fact]
    public void Reads_several_teachers()
    {
        var credit = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij-credits-25rgf").Assessments
            .Single(a => a.Group == "25РГФ2д");

        Assert.Equal("Основы научно-исследовательской деятельности (языкознание/ литературоведение)", credit.Subject);
        Assert.Equal(new[] { "Зайцева И. П.", "Кунтыш М. Ф." }, credit.Teachers);
        Assert.Equal(new TimeOnly(14, 40), credit.Start);
    }

    [Fact]
    public void Keeps_language_subgroups()
    {
        var group = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij-credits-25rgf").Groups[0];

        Assert.Equal(new[] { "25РГФ1д_1_А", "25РГФ1д_1_Н", "25РГФ1д_2_А" }, group.Subgroups);
    }

    [Fact]
    public void Reads_file_without_subgroup_row()
    {
        var schedule = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij-practice-2");
        var credit = Assert.Single(schedule.Assessments);

        Assert.Equal("РАСПИСАНИЕ ДИФФЕРЕНЦИРОВАННОГО ЗАЧЕТА ПО ПРАКТИКЕ", schedule.Title);
        Assert.Empty(schedule.Groups[0].Subgroups);
        Assert.Equal("25БФ1д", credit.Group);
        Assert.Empty(credit.Subgroups);
        Assert.Equal(new DateOnly(2026, 11, 24), credit.Date);
        Assert.Equal("Адаптационно-педагогическая", credit.Subject);
        Assert.Equal(new[] { "Дедова Е. С." }, credit.Teachers);
        Assert.Equal("ауд. 607", credit.Room);
    }

    [Fact]
    public void Reads_day_spanning_several_rows()
    {
        // 24.12.2026 takes two rows; the second one has no date of its own.
        var day = Parse("sotsialnoj-pedagogiki-i-psikhologii-credits-1").Assessments
            .Where(a => a.Date == new DateOnly(2026, 12, 24))
            .ToList();

        Assert.Equal(6, day.Count);
        Assert.Contains(day, a => a.Subgroups.SequenceEqual(new[] { "26СПиПО1д_1" }) && a.Start == new TimeOnly(13, 5));
    }

    [Fact]
    public void Allows_missing_room()
    {
        var credit = Parse("pedagogicheskij-credits-1").Assessments
            .Single(a => a.Group == "26НО1д" && a.Date == new DateOnly(2026, 10, 27) && a.Start == new TimeOnly(14, 40));

        Assert.Null(credit.Room);
        Assert.Equal(new[] { "Шаврова Е. В." }, credit.Teachers);
    }

    [Fact]
    public void Drops_program_length_from_specialty()
    {
        Assert.Equal("Психология", Parse("sotsialnoj-pedagogiki-i-psikhologii-exams-1").Groups[0].Specialty);
    }

    [Fact]
    public void Reads_note_after_time()
    {
        var defense = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-bf").Assessments[0];

        Assert.StartsWith("Защита курсовой работы по учебным дисциплинам модулей", defense.Subject);
        Assert.Equal("ауд. 630", defense.Room);
        Assert.Equal(new TimeOnly(8, 0), defense.Start);
        Assert.Equal("в соответствии с графиком защиты кафедры белорусской и русской филологии", defense.Note);
        Assert.Empty(defense.Teachers);
    }

    [Fact]
    public void Treats_subgroup_repeating_group_as_no_subgroups()
    {
        var schedule = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-bf");

        Assert.Empty(schedule.Groups.Single().Subgroups);
        Assert.All(schedule.Assessments, a => Assert.Empty(a.Subgroups));
    }

    [Fact]
    public void Reads_date_without_leading_zero()
    {
        var defense = Parse("sotsialnoj-pedagogiki-i-psikhologii-defenses").Assessments[0];

        Assert.Equal(new DateOnly(2026, 12, 9), defense.Date);
        Assert.Equal("23СПиПО1д", defense.Group);
        Assert.Equal("ауд. 35 (ФСП, ФФКиС)", defense.Room);
        Assert.Null(defense.Note);
    }

    [Fact]
    public void Reads_legacy_xls()
    {
        var path = Fixture.Assessment("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-io", ".xls");
        var schedule = AssessmentSheet.Parse(Sheet.Load(path));

        Assert.Equal(AssessmentKind.Defense, schedule.Kind);
        Assert.Equal(new[] { "ауд. 613", "ауд. 531" }, schedule.Assessments.Select(a => a.Room));
        Assert.All(schedule.Assessments, a =>
        {
            Assert.Equal("23ИО1д", a.Group);
            Assert.Equal(new DateOnly(2026, 12, 21), a.Date);
            Assert.Equal(new TimeOnly(13, 5), a.Start);
            Assert.Equal("в соответствии с графиком защиты кафедры истории и культурного наследия", a.Note);
        });
    }

    [Fact]
    public void Trusts_group_name_over_file_header()
    {
        // The header says «Дневная форма получения образования», but 23ПИнж1з is a part-time group.
        var schedule = Parse("matematiki-i-it-practice-part-time");

        Assert.Equal("Математики и информационных технологий", schedule.Faculty);
        Assert.Equal(StudyForm.FullTime, schedule.StudyForm);
        Assert.Equal(StudyForm.PartTime, schedule.Groups.Single(g => g.Name == "23ПИнж1з").StudyForm);
    }

    [Fact]
    public void Reads_english_exam_cell()
    {
        var schedule = Parse("obucheniya-inostrannykh-grazhdan-exams-1");
        var consultation = schedule.Assessments[0];
        var exam = schedule.Assessments[1];

        Assert.Equal("EXAMINATION SCHEDULE", schedule.Title);
        Assert.Equal("The faculty of foreign citizens training", schedule.Faculty);
        Assert.Equal(StudyForm.FullTime, schedule.StudyForm);

        Assert.True(consultation.IsConsultation);
        Assert.Equal("Philosophy", consultation.Subject);
        Assert.Equal(new DateOnly(2026, 12, 29), consultation.Date);
        Assert.Equal(new TimeOnly(14, 40), consultation.Start);

        Assert.False(exam.IsConsultation);
        Assert.Equal("26ПИ1д_АНГЛ", exam.Group);
        Assert.Equal(new[] { "26ПИ1д_АНГЛ_1" }, exam.Subgroups);
        Assert.Equal("Philosophy", exam.Subject);
        Assert.Equal(new[] { "Golubev V. A." }, exam.Teachers);
        Assert.Equal("Academic building No. 1, room 208 (33 Moskovsky Avenue)", exam.Room);
        Assert.Equal(new TimeOnly(9, 35), exam.Start);
        Assert.Null(exam.Note);
    }

    [Fact]
    public void Reads_english_course_and_specialty_headers()
    {
        // The course is «1 year» over one column and «1 курс» over the others; a merged «2 year» over all in credits.
        Assert.All(Parse("obucheniya-inostrannykh-grazhdan-exams-1").Groups, g => Assert.Equal(1, g.Course));
        var groups = Parse("obucheniya-inostrannykh-grazhdan-credits-2").Groups;

        Assert.All(groups, g => Assert.Equal(2, g.Course));
        Assert.Equal("Applied computer science", groups.Single(g => g.Name == "25ПИ1д_АНГЛ").Specialty);
        Assert.Equal("Программная инженерия (для граждан КНР)", groups.Single(g => g.Name == "25ПИнж1д_АНГЛ").Specialty);
    }

    [Fact]
    public void Reads_english_teachers_with_two_letter_initials()
    {
        var defense = Parse("obucheniya-inostrannykh-grazhdan-credits-2").Assessments
            .Single(a => a.Date == new DateOnly(2026, 12, 11));

        Assert.Equal("Coursework defense", defense.Subject);
        Assert.Equal(
            new[] { "Moroz O. L.", "Rayemskaya E. D.", "Unukovich Zh. Yu.", "Borbotko P. V." },
            defense.Teachers);
        Assert.Equal(new TimeOnly(18, 10), defense.Start);
    }

    [Fact]
    public void Rejects_class_schedule()
    {
        Assert.Throws<InvalidDataException>(() =>
            AssessmentSheet.Parse(Sheet.Load(Fixture.Timetable("pedagogicheskij-full-time-1"))));
    }

    [Fact]
    public void Takes_a_date_in_a_note_for_a_date_not_a_time()
    {
        // «31.12» looks like a time, but there is no 31 o'clock: the start is 14:40, the rest is a note.
        var schedule = AssessmentSheet.Parse(Exams("04.01.2027 Понедельник",
            "Общая психология доц. Бахмат Е. М. ауд. 38, 14:40, отчёты сдать до 31.12"));

        var exam = Assert.Single(schedule.Assessments);
        Assert.Equal(new TimeOnly(14, 40), exam.Start);
        Assert.Equal("отчёты сдать до 31.12", exam.Note);
    }

    [Fact]
    public void Reports_a_date_that_does_not_exist()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            AssessmentSheet.Parse(Exams("31.02.2027 Среда", "Общая психология доц. Бахмат Е. М. ауд. 38, 14:40")));

        Assert.Contains("31.02.2027", error.Message);
    }

    [Fact]
    public void Reads_a_real_excel_date_and_goes_on()
    {
        // A date typed in by hand is not text: it must neither be lost nor end the table like a signature does.
        var schedule = AssessmentSheet.Parse(Exams(
            new DateTime(2027, 1, 4), "Общая психология доц. Бахмат Е. М. ауд. 38, 14:40",
            new object?[] { "05.01.2027 Вторник", "Консульт. Возрастная психология доц. Бахмат Е. М. ауд. 38, 11:30" }));

        Assert.Equal(new[] { new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 5) }, schedule.Assessments.Select(a => a.Date));
    }

    /// <summary>The smallest exam schedule: one group, one day, and more rows if needed.</summary>
    private static Sheet Exams(object date, string cell, params object?[][] more) => Sheet.FromRows(
    [
        ["РАСПИСАНИЕ ЭКЗАМЕНОВ"],
        ["Дата", "1 курс"],
        ["", "Психология"],
        ["", "26Пс1д"],
        [date, cell],
        .. more,
    ]);

    private static AssessmentSchedule Parse(string fixture) => AssessmentSheet.Parse(Sheet.Load(Fixture.Assessment(fixture)));
}
