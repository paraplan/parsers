namespace Paraplan.Parsers.Vsce.Parsing;

/// <summary>The groups and their classes by date, ready to hand over.</summary>
/// <param name="Published">The days with a schedule, and which departments it covers on each.</param>
/// <param name="Days">
/// One entry per group and day its department has a schedule for, so that a day without classes is told from a day
/// nobody published: an empty <see cref="GroupDay.Lessons"/> means no classes.
/// </param>
/// <param name="Problems">What is wrong with the data; any of them fails the run.</param>
/// <param name="Warnings">What looks odd but may be right, for a person to check.</param>
public sealed record ParsedSchedule(
    IReadOnlyList<PublishedDay> Published,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<GroupDay> Days,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Warnings);

/// <summary>A day with a schedule.</summary>
/// <param name="Bells">The bell schedule's name: «Основное», «Суббота».</param>
/// <param name="Areas">
/// The departments with a schedule that day: «ССО», «ПТО». The college publishes them apart, «ПТО» days ahead of «ССО».
/// </param>
public sealed record PublishedDay(DateOnly Date, string? Bells, IReadOnlyList<string> Areas);

/// <param name="Id">The API's group id.</param>
/// <param name="Name">For example, «ПА-1».</param>
/// <param name="FullName">For example, «9ПА-1»: the 9 says the group was admitted after the 9th grade.</param>
/// <param name="Area">The department: «ССО» (secondary specialized) or «ПТО» (vocational).</param>
public sealed record Group(int Id, string Name, string? FullName, string Area, int? Course, StudyForm StudyForm);

public sealed record GroupDay(string Group, DateOnly Date, IReadOnlyList<Lesson> Lessons);

/// <summary>
/// One class of one group on one date: one or more academic hours of 45 minutes in a row with the same subject,
/// teacher and room, as the college's site shows them.
/// </summary>
/// <param name="Number">The first academic hour, from 0 at 08:00.</param>
/// <param name="Hours">How many academic hours in a row: 2 for a usual class, 6 for a day of practice.</param>
/// <param name="Start">
/// Null when the day's bells stop before the hour: the shortened bells of some days («Пара 1 час») have fewer hours
/// than the classes that day, and the college's site shows those classes without a time too.
/// </param>
/// <param name="End">Null when the day's bells stop before the last hour, as for <paramref name="Start"/>.</param>
/// <param name="Subject">As the schedule abbreviates it: «Конструир. приборов», «Практика Т».</param>
/// <param name="Audience">The part of the group the class is for, «подгр. 1»; null when it is for the whole group.</param>
/// <param name="Teacher">«Фамилия И. О.», several separated by commas.</param>
/// <param name="Room">For example, «2.9», «с/з».</param>
public sealed record Lesson(
    string Group,
    DateOnly Date,
    int Number,
    int Hours,
    TimeOnly? Start,
    TimeOnly? End,
    string Subject,
    LessonType? Type,
    string? Audience,
    string? Teacher,
    string? Room)
{
    /// <summary>The last academic hour.</summary>
    public int LastNumber => Number + Hours - 1;
}
