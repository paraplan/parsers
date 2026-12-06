using Paraplan.Parsers.Vstu.Api;

namespace Paraplan.Parsers.Vstu.Parsing;

/// <summary>The groups and their classes by date, ready to hand over.</summary>
/// <param name="Week">The cycle the dates were worked out with; null when the week could not be read.</param>
/// <param name="Days">
/// One entry per group and day from the group's first rule to its last, so that a day without classes is told from
/// a day nobody published: an empty <see cref="GroupDay.Lessons"/> means no classes.
/// </param>
/// <param name="Problems">What is wrong with the data; any of them fails the run.</param>
/// <param name="Warnings">What looks odd but may be right, for a person to check.</param>
public sealed record ParsedSchedule(
    WeekCycle? Week,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<GroupDay> Days,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Warnings);

/// <param name="Id">The API's group id.</param>
/// <param name="Name">For example, «Ит-13».</param>
/// <param name="Level">«Бакалавриат», «Магистратура», «Непрерывное».</param>
public sealed record Group(
    int Id,
    string Name,
    GroupList List,
    StudyForm StudyForm,
    string? Faculty,
    int? Course,
    string? Specialty,
    string? Level);

public sealed record GroupDay(string Group, DateOnly Date, IReadOnlyList<Lesson> Lessons);

/// <summary>One class of one group on one date.</summary>
/// <param name="Audience">
/// The part of the group the class is for: «подгр. 1», «Швейники». Null when it is for the whole group.
/// </param>
/// <param name="Teacher">«Фамилия И. О.», several separated by commas.</param>
/// <param name="Room">For example, «148а»; several separated by commas.</param>
/// <param name="Ids">The API rules the class comes from: one per teacher or room when there are several.</param>
public sealed record Lesson(
    string Group,
    DateOnly Date,
    int Number,
    TimeOnly Start,
    TimeOnly End,
    string Subject,
    LessonType? Type,
    string? Audience,
    string? Teacher,
    string? Room,
    IReadOnlyList<long> Ids);
