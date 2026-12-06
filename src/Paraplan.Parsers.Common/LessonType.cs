namespace Paraplan.Parsers.Common;

/// <summary>What kind of class it is, whatever the source calls it: «Лек», «лек», «lecture» are all <see cref="Lecture"/>.</summary>
/// <remarks>Language-neutral, so the app can show it in the student's language, English schedules included.</remarks>
public enum LessonType
{
    /// <summary>«Лек», «lecture».</summary>
    Lecture,
    /// <summary>«ПЗ», practical class or seminar.</summary>
    Practice,
    /// <summary>«Лаб», «laboratory».</summary>
    Lab,
    /// <summary>«Зач», «Зачет», «credit».</summary>
    Credit,
    /// <summary>«Экз», «Экзамен», «exam».</summary>
    Exam,
    /// <summary>«Конс», a consultation before an exam.</summary>
    Consultation,
    /// <summary>«Куср», coursework.</summary>
    Coursework,
    /// <summary>«КонтРаб», a test paper.</summary>
    Test,
    /// <summary>«Вне», an out-of-class activity.</summary>
    Extracurricular,
    /// <summary>«УСР», «GIW»: guided independent work.</summary>
    IndependentWork,
}
