namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>A link to a schedule spreadsheet found on a faculty page.</summary>
/// <param name="Faculty">The faculty whose page links to the file; the file itself names its faculty too.</param>
/// <param name="Title">Link text.</param>
/// <param name="Kind">
/// Taken from the link text, so only a hint: calendars are skipped by it, but the parser is chosen by the file's layout
/// (see <c>Parsing.Layouts</c>).
/// </param>
/// <remarks>
/// The form of study is not taken from the page: faculties put part-time files into the full-time column and back.
/// It is read from the file instead, see <c>Parsing.StudyForms</c>.
/// </remarks>
public sealed record ScheduleFile(
    Faculty Faculty,
    string Title,
    Uri Url,
    ScheduleKind Kind);

public enum ScheduleKind
{
    Unknown,
    /// <summary>Classes, including schedule changes.</summary>
    Classes,
    /// <summary>Credit tests («зачёты»), including graded and internship ones.</summary>
    Credits,
    Exams,
    /// <summary>Coursework defenses.</summary>
    Defenses,
    /// <summary>Academic calendar («график образовательного процесса»).</summary>
    Calendar,
}
