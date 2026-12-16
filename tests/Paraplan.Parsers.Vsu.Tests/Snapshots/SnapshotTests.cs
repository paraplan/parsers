using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Snapshots;

/// <summary>
/// The full parse result of every fixture, compared with an approved snapshot next to this file.
/// Any change in parsed data shows up as a diff of a <c>.verified.txt</c> file — in the IDE and in pull requests.
/// </summary>
/// <remarks>
/// Fixtures are frozen copies of the site, so these snapshots change only when the parser does.
/// After an intended change, review the <c>.received.txt</c> files and accept them (see README).
/// </remarks>
public class SnapshotTests
{
    [Fact]
    public Task Index_page() =>
        Verify(IndexPage.Parse(Fixture.Index()))
            .UseDirectory("discovery")
            .UseFileName("index");

    [Theory]
    [InlineData("matematiki-i-it")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij")]
    [InlineData("pedagogicheskij-fakultet")]
    [InlineData("yuridicheskij")]
    public Task Faculty_page(string slug) =>
        Verify(FacultyPage.Parse(new Faculty(slug, slug), Fixture.Faculty(slug)))
            .UseDirectory("discovery")
            .UseFileName(slug);

    [Theory]
    [InlineData("pedagogicheskij-full-time-1")]
    [InlineData("obucheniya-inostrannykh-grazhdan-full-time-1")]
    [InlineData("yuridicheskij-part-time")]
    [InlineData("fizicheskoj-kultury-i-sporta-full-time")]
    public Task Timetable(string fixture) =>
        Verify(TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture))))
            .UseDirectory("timetables")
            .UseFileName(fixture);

    [Theory]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-exams-1", ".xlsx")]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-credits-1", ".xlsx")]
    [InlineData("pedagogicheskij-credits-1", ".xlsx")]
    [InlineData("yuridicheskij-part-time-credits-1", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-credits-25rgf", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-practice-2", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-bf", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-io", ".xls")]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-defenses", ".xlsx")]
    [InlineData("matematiki-i-it-practice-part-time", ".xlsx")]
    [InlineData("obucheniya-inostrannykh-grazhdan-exams-1", ".xlsx")]
    [InlineData("obucheniya-inostrannykh-grazhdan-credits-2", ".xlsx")]
    public Task Assessment_schedule(string fixture, string extension) =>
        Verify(AssessmentSheet.Parse(Sheet.Load(Fixture.Assessment(fixture, extension))))
            .UseDirectory("assessments")
            .UseFileName(fixture);
}
