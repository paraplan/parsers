using System.Text.Json.Serialization;

namespace Paraplan.Parsers.Vsce.Api;

// The API's own shapes, only the fields the parser uses. Unknown fields are ignored, so new ones do not break it.
// Numbers come as strings or as numbers, «"1"» and «1», even in one response: both read the same.
// Maps keyed by number are PHP arrays: an object, or an array when the keys run 0, 1, 2… (see PhpArrayConverter).

/// <summary>
/// One day of the whole college: the bell times and, by department, the groups with classes that day and the teachers.
/// A group without classes is not listed; a department with no group published is not either.
/// </summary>
public sealed record ApiDay
{
    public DateOnly Date { get; init; }

    public ApiBells? Bells { get; init; }

    public IReadOnlyList<ApiArea> Areas { get; init; } = [];
}

/// <summary>An entry of the system's catalogs: a department, a group, a room, a teacher, a bell schedule.</summary>
public sealed record ApiItem
{
    /// <summary>The id, «43».</summary>
    public string Value { get; init; } = "";

    /// <summary>The short name: «ПА-1», «2.9», «Шульженко С.В.».</summary>
    public string Name { get; init; } = "";

    /// <summary>The full name: «9ПА-1», «Лаборатория автоматики …», «Шульженко Светлана Валентиновна».</summary>
    public string? Fullname { get; init; }
}

/// <summary>The day's bell schedule: «Основное» on weekdays, «Суббота» on most Saturdays.</summary>
public sealed record ApiBells
{
    public ApiItem? Id { get; init; }

    public string? Name { get; init; }

    /// <summary>Academic hours of 45 minutes, from hour 0 at 08:00: hour <c>n</c> of a group is <c>Hours[n]</c>.</summary>
    public IReadOnlyList<ApiBell> Hours { get; init; } = [];
}

public sealed record ApiBell
{
    public TimeOnly Start { get; init; }

    public TimeOnly End { get; init; }
}

/// <summary>A department («отделение»): «ССО», secondary specialized education, or «ПТО», vocational.</summary>
public sealed record ApiArea
{
    public ApiItem Area { get; init; } = new();

    public IReadOnlyList<ApiGroup> Groups { get; init; } = [];

    public IReadOnlyList<ApiLecturer> Lecturers { get; init; } = [];
}

public sealed record ApiGroup
{
    /// <summary>«ПА-1» and its full name «9ПА-1»: admitted after the 9th grade.</summary>
    public ApiItem Group { get; init; } = new();

    /// <summary>True for part-time groups, «ЭСз-1».</summary>
    public bool Extramural { get; init; }

    public int? Course { get; init; }

    /// <summary>
    /// The group's classes: by academic hour, then by subgroup. Subgroup 0 is the whole group, 1 and 2 its halves.
    /// </summary>
    public Dictionary<int, Dictionary<int, ApiClass>> Hours { get; init; } = [];
}

/// <summary>What a group or one of its subgroups does in one academic hour.</summary>
public sealed record ApiClass
{
    /// <summary>The subject as the schedule abbreviates it, «Конструир. приборов», or an activity, «Практика Т».</summary>
    public string Occupation { get; init; } = "";

    /// <summary>Null for classes without a room: practice, self-study.</summary>
    public ApiItem? Room { get; init; }

    /// <summary>
    /// How many subgroups the group is split into for the subject; a number rather than a string where the
    /// subgroups join groups of other departments, as in foreign language sections.
    /// </summary>
    public int? Subgroups { get; init; }
}

/// <summary>A teacher and the classes they give that day. Groups name no teacher: this is the only link.</summary>
public sealed record ApiLecturer
{
    public ApiItem Lecturer { get; init; } = new();

    /// <summary>
    /// By academic hour, an entry for each group taught then: two for two groups at once. A section that joins
    /// several groups has an entry under its own name, «Н-2-2026», once per group in it.
    /// </summary>
    public Dictionary<int, IReadOnlyList<ApiLecturerHour>> Hours { get; init; } = [];
}

public sealed record ApiLecturerHour
{
    /// <summary>The group's short name, «ПА-1», or a section's, «Н-2-2026».</summary>
    public string Group { get; init; } = "";

    public ApiItem? Room { get; init; }
}

/// <summary>What the API answers instead of a day: an error, or no schedule for the date.</summary>
public sealed record ApiError
{
    /// <summary>0 for «Расписание не найдено» (HTTP 400) and for a server failure (HTTP 500); negative for a refused request.</summary>
    public int Code { get; init; }

    public string Message { get; init; } = "";

    /// <summary>With HTTP 400 and code 0, the date has no schedule: not published yet, a Sunday, a holiday.</summary>
    [JsonIgnore]
    public bool IsNoSchedule => Code == 0 && Message.Contains("не найдено", StringComparison.OrdinalIgnoreCase);
}
