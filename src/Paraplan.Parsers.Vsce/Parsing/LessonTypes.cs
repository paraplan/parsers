namespace Paraplan.Parsers.Vsce.Parsing;

/// <summary>Reads a <see cref="LessonType"/> from what a class is called.</summary>
/// <remarks>
/// The API has no class types: a class is its subject, «Математика». A few names are a type themselves, and only
/// those get one. Everything else, practice and self-study included, has none, and a name not seen before is a subject.
/// </remarks>
public static class LessonTypes
{
    /// <summary>Every such name in the 2026 autumn semester, with «е» for «ё» as well in case it is typed so.</summary>
    private static readonly Dictionary<string, LessonType> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Консультация"] = LessonType.Consultation,
        ["Экзамен"] = LessonType.Exam,
        // The qualification exam that ends vocational training.
        ["Кв. экзамен"] = LessonType.Exam,
        ["Зачёт"] = LessonType.Credit,
        ["Зачет"] = LessonType.Credit,
    };

    /// <summary>«Консультация» → Consultation, «Кв. экзамен» → Exam; null for a subject.</summary>
    public static LessonType? Parse(string name) =>
        Names.TryGetValue(name.Squash(), out var type) ? type : null;
}
