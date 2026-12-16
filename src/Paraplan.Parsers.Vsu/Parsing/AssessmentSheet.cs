using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>Parses a credit, exam or coursework defense schedule. Every VSU faculty exports them from the same system.</summary>
/// <remarks>
/// <code>
///  7  РАСПИСАНИЕ ЭКЗАМЕНОВ                                           ← kind
/// 12  A: Дата   B: 1 курс                 D: 1 курс                  ← course
/// 13            B: Психология (8сем)      D: …                       ← specialty
/// 14            B: 26Пс1д                 D: 26Пс2д                  ← group
/// 15            B: 26Пс1д_1  C: 26Пс1д_2  D: 26Пс2д_1                ← subgroup (missing or repeating the group in some files)
/// 16  A: 04.01.2027 Понедельник   B: Консульт. Деятельность практического психолога
///                                    ст.преп. Каратерзи В. А.
///                                    ауд. 13 (ФСП, ФФКиС), 14:40
/// </code>
/// One row per day; a day may take several rows when its date cell is left empty below.
/// Everything about an assessment is in one cell: subject, teachers, room, start time and sometimes a note.
/// Signatures below the table («Декан …», «Согласовано») end it.
///
/// The Faculty for Foreign Citizens also writes the same layout in English for its English-taught groups:
/// <code>
///  7  EXAMINATION SCHEDULE                                           ← kind: also CREDIT TEST, DEFENSE
/// 12  A: Date   F: 1 year                                            ← «1 курс» in some columns
/// 16  A: 29.12.2026 Tuesday   F: Philosophy (consultation)
///                                Golubev V.A.
///                                Academic building No. 1, room 208 (33 Moskovsky Avenue)
///                                14:40
/// </code>
/// </remarks>
public static partial class AssessmentSheet
{
    private const int DateColumn = 1;
    private const int FirstGroupColumn = 2;
    private const string Consultation = "Консульт.";
    private const string EnglishConsultation = "(consultation)";

    /// <summary>Whether the sheet looks like a session schedule: it has a «Дата» («Date») header.</summary>
    public static bool Fits(Sheet sheet) => HeaderRow(sheet) is not null;

    public static AssessmentSchedule Parse(Sheet sheet)
    {
        var headerRow = HeaderRow(sheet) ?? throw Invalid("Header row («Дата» / «Date») not found.");

        var title = Enumerable.Range(1, headerRow - 1)
            .Select(row => sheet[row, DateColumn])
            .FirstOrDefault(text => Title().IsMatch(text))
            ?? throw Invalid("Title («РАСПИСАНИЕ …» / «… SCHEDULE») not found.");

        var firstRow = sheet.FindRow(headerRow + 1, row => Dates.Read(sheet, row, DateColumn) is not null)
            ?? throw Invalid("No dates found.");

        // Course, specialty, group and, if present, subgroup rows.
        int? subgroupRow = (firstRow - headerRow) switch
        {
            4 => headerRow + 3,
            3 => null,
            var rows => throw Invalid($"Expected 3 or 4 header rows, found {rows}."),
        };

        var header = FileHeader.Read(sheet, headerRow);
        var (groups, slots) = GroupHeader.Read(
            sheet, FirstGroupColumn, headerRow, headerRow + 1, headerRow + 2, subgroupRow, header.StudyForm);

        return new AssessmentSchedule(
            header.Faculty, header.StudyForm, KindOf(title), title, groups, ReadAssessments(sheet, firstRow, slots));
    }

    private static int? HeaderRow(Sheet sheet) => sheet.FindRow(1, row => sheet[row, DateColumn] is "Дата" or "Date");

    private static List<Assessment> ReadAssessments(Sheet sheet, int firstRow, SortedDictionary<int, Slot> slots)
    {
        var assessments = new List<Assessment>();
        DateOnly? date = null;

        for (var row = firstRow; row <= sheet.RowCount; row++)
        {
            if (Dates.Read(sheet, row, DateColumn) is { } day)
                date = day;
            else if (sheet[row, DateColumn].Length > 0)
                break; // Signatures below the table.

            foreach (var column in slots.Keys)
            {
                var text = sheet[row, column];
                if (text.Length == 0 || !sheet.IsAnchor(row, column))
                    continue;

                var entry = ParseEntry(text);
                foreach (var (group, subgroups) in GroupHeader.Attendees(slots, sheet.AreaOf(row, column)))
                {
                    assessments.Add(new Assessment(
                        group, subgroups, date!.Value, entry.Start, entry.Subject,
                        entry.IsConsultation, entry.Teachers, entry.Room, entry.Note));
                }
            }
        }

        return assessments;
    }

    /// <summary>
    /// «Консульт. Общая психология доц. Бахмат Е. М. ауд. 38 (ФСП, ФФКиС), 14:40»:
    /// the last time in the cell, a note after it, room from the last «ауд.» before it,
    /// teachers by their initials and the subject before them.
    /// Works the same whether the parts are on separate lines or on one.
    /// In English: «Philosophy (consultation) Golubev V.A. Academic building No. 1, room 208 (33 Moskovsky Avenue) 14:40».
    /// </summary>
    private static Entry ParseEntry(string text)
    {
        var rest = text;

        TimeOnly? start = null;
        string? note = null;
        if (Time().Matches(rest) is { Count: > 0 } times)
        {
            var time = times[^1];
            start = new TimeOnly(int.Parse(time.Groups["hour"].Value), int.Parse(time.Groups["minute"].Value));
            note = Text.Clean(rest[(time.Index + time.Length)..]).TrimStart(',', ' ');
            note = note.Length > 0 ? note : null;
            rest = rest[..time.Index];
        }

        string? room = null;
        var roomAt = Math.Max(
            rest.LastIndexOf("ауд.", StringComparison.OrdinalIgnoreCase),
            rest.LastIndexOf("Academic building", StringComparison.OrdinalIgnoreCase));
        if (roomAt >= 0)
        {
            room = Text.Room(rest[roomAt..]).TrimEnd(',', ' ');
            room = room.Length > 0 ? room : null;
            rest = rest[..roomAt];
        }

        var teachers = Teacher().Matches(rest);
        if (teachers.Count > 0)
            rest = rest[..teachers[0].Index];

        var subject = rest.Squash();
        var isConsultation = subject.StartsWith(Consultation, StringComparison.Ordinal);
        if (isConsultation)
            subject = subject[Consultation.Length..].Squash();
        else if (subject.EndsWith(EnglishConsultation, StringComparison.OrdinalIgnoreCase))
        {
            isConsultation = true;
            subject = subject[..^EnglishConsultation.Length].Squash();
        }

        return new Entry(
            Text.Clean(subject).TrimEnd(',', ' '),
            isConsultation,
            teachers.Select(m => Text.People(m.Groups["name"].Value)).ToList(),
            room,
            start,
            note);
    }

    private static AssessmentKind KindOf(string title) =>
        Mentions(title, "ЗАЩИТ", "DEFEN") ? AssessmentKind.Defense
        : Mentions(title, "ЭКЗАМЕН", "EXAM") ? AssessmentKind.Exam
        : Mentions(title, "ЗАЧ", "CREDIT") ? AssessmentKind.Credit
        : throw Invalid($"Unknown kind in «{title}».");

    private static bool Mentions(string text, params string[] words) =>
        words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static InvalidDataException Invalid(string message) => new($"Unexpected assessment layout: {message}");

    private sealed record Entry(
        string Subject, bool IsConsultation, IReadOnlyList<string> Teachers, string? Room, TimeOnly? Start, string? Note);

    // «14:40» or «11.30», not part of a longer number and only a real time: «до 31.12» is not one.
    [GeneratedRegex(@"(?<!\d)(?<hour>[01]?\d|2[0-3])[:.](?<minute>[0-5]\d)(?!\d)")]
    private static partial Regex Time();

    // «РАСПИСАНИЕ ЭКЗАМЕНОВ» or «EXAMINATION SCHEDULE», «CREDIT TEST SCHEDULE».
    [GeneratedRegex(@"^РАСПИСАНИЕ|\bSCHEDULE\b", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    // An optional academic title, then «Фамилия И. О.»; the second initial is sometimes lowercase («М.ф.»).
    // In English the initials may take two letters: «Golubev V.A.», «Unukovich Zh.Yu.».
    [GeneratedRegex(@"(?:(?:ст\.\s*)?преп\.|доц\.|проф\.|асс\.|ассист\.)?\s*(?<name>[А-ЯЁ][а-яё]+(?:-[А-ЯЁ][а-яё]+)?\s+[А-ЯЁ]\.\s*[А-ЯЁа-яё]\.|[A-Z][a-z]+(?:-[A-Z][a-z]+)?\s+[A-Z][a-z]?\.\s*[A-Z][a-z]?\.)")]
    private static partial Regex Teacher();
}
