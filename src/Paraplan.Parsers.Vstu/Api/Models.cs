namespace Paraplan.Parsers.Vstu.Api;

// The API's own shapes, only the fields the parser uses. Unknown fields are ignored, so new ones do not break it.

/// <summary>A group in a group list such as <c>/schedule/group/daytime</c>.</summary>
public sealed record ApiGroup
{
    public int Id { get; init; }

    /// <summary>For example, «Ит-13», «ЗИт-4в».</summary>
    public string Name { get; init; } = "";

    /// <summary>For example, «Информационных технологий и робототехники».</summary>
    public string? FacultyName { get; init; }

    /// <summary>«DAYTIME» or «CORRESPONDENCE».</summary>
    public string? FacultyType { get; init; }

    public int? CurrentCourse { get; init; }

    /// <summary>«Бакалавриат», «Магистратура», «Непрерывное».</summary>
    public string? EducationLevel { get; init; }

    public ApiSpecialty? Spec { get; init; }
}

public sealed record ApiSpecialty
{
    /// <summary>For example, «Информационные системы и технологии».</summary>
    public string? Name { get; init; }

    /// <summary>For example, «6-05-0611-01».</summary>
    public string? SpecCode { get; init; }
}

/// <summary>
/// One rule of a group's schedule: a class on a day of the week, in some weeks of the four-week cycle,
/// between two dates. A full-time group has rules for the whole semester; a part-time group has one-day rules,
/// with the start and end on the same date.
/// </summary>
public sealed record ApiLesson
{
    public long Id { get; init; }

    /// <summary>True for part-time groups.</summary>
    public bool Correspondence { get; init; }

    /// <summary>The group the rule belongs to, with all the fields of its list entry.</summary>
    public ApiGroup? Group { get; init; }

    public ApiTeacher? Teacher { get; init; }

    /// <summary>
    /// Which weeks of the four-week cycle: «Всегда»; «Числитель» (1st and 3rd) or «Знаменатель» (2nd and 4th);
    /// or one week, «Первая», «Вторая», «Третья», «Четвертая».
    /// </summary>
    public string WeekType { get; init; } = "";

    /// <summary>0 is Monday, 5 is Saturday.</summary>
    public int LessonDay { get; init; }

    /// <summary>«Все» for the whole group, «1», «2», «3», or a part by trade: «Швейники», «Обувщики», «Текстильщики».</summary>
    public string SubGroup { get; init; } = "";

    /// <summary>Class number within the day («пара»), 1 to 7.</summary>
    public int LessonNumber { get; init; }

    /// <summary>
    /// Values 0 to 5; probably the building («корпус»). The site does not show it, but tells classes apart by it.
    /// </summary>
    public int Frame { get; init; }

    /// <summary>The room, for example «148а».</summary>
    public string? Location { get; init; }

    public int DisciplineId { get; init; }

    public string DisciplineName { get; init; } = "";

    /// <summary>«Лекция», «Практическая работа», «Экзамен», …</summary>
    public string TypeClassName { get; init; } = "";

    /// <summary>«ЛК», «ПР», «ЭКЗ», …</summary>
    public string? ShortTypeClassName { get; init; }

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }

    /// <summary>Minutes to move the class from its bell time; 0 so far.</summary>
    public int TimeOffset { get; init; }

    /// <summary>«ACTIVE» so far.</summary>
    public string? Status { get; init; }
}

public sealed record ApiTeacher
{
    public int Id { get; init; }

    /// <summary>For example, «Науменко А. М.».</summary>
    public string? FullName { get; init; }
}

/// <summary>The current week, from <c>/schedule/week</c>.</summary>
public sealed record ApiWeek
{
    /// <summary>The week of the four-week cycle, «1» to «4».</summary>
    public string NumberOfWeek { get; init; } = "";

    /// <summary>«Числитель» or «Знаменатель».</summary>
    public string? NameOfWeek { get; init; }

    /// <summary>Today on the server.</summary>
    public DateOnly Date { get; init; }
}
