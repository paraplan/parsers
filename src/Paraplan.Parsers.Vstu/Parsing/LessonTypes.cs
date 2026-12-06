namespace Paraplan.Parsers.Vstu.Parsing;

/// <summary>Reads a <see cref="LessonType"/> from the API's type names.</summary>
public static class LessonTypes
{
    /// <summary>Every type name seen in the API, with «е» for «ё» as well in case it is typed so.</summary>
    private static readonly Dictionary<string, LessonType> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Лекция"] = LessonType.Lecture,
        ["Практическая работа"] = LessonType.Practice,
        ["Семинар"] = LessonType.Practice,
        ["Лабораторная работа"] = LessonType.Lab,
        ["Зачёт"] = LessonType.Credit,
        ["Зачет"] = LessonType.Credit,
        ["Дифференцированный зачёт"] = LessonType.Credit,
        ["Дифференцированный зачет"] = LessonType.Credit,
        ["Экзамен"] = LessonType.Exam,
        // Design specialties show their work instead of an exam; the site counts it as one.
        ["Экзаменационный просмотр"] = LessonType.Exam,
        ["Консультация"] = LessonType.Consultation,
        ["Консультация. Экзамен"] = LessonType.Consultation,
    };

    /// <summary>«Лекция» → Lecture, «Консультация. Экзамен» → Consultation; null for a name not seen before.</summary>
    public static LessonType? Parse(string name) =>
        Names.TryGetValue(name.Squash(), out var type) ? type : null;
}
