namespace Paraplan.Parsers.Vstu.Api;

/// <summary>The lists of groups the site offers; a group is in one of them.</summary>
public enum GroupList
{
    /// <summary>Full-time bachelor's groups.</summary>
    Daytime,
    /// <summary>Part-time groups.</summary>
    Correspondence,
    /// <summary>Master's groups («магистратура»).</summary>
    Master,
    /// <summary>Retraining («ФПК», «факультет повышения квалификации»); empty so far.</summary>
    Retraining,
}

/// <summary>
/// The API the site's own page uses: <c>https://schedule.vstu.by/api/v1/schedule/…</c>.
/// Endpoints are named by their path below that, «week», «group/338», which is also how the archive knows them.
/// </summary>
/// <remarks>The site is behind a bot check (Anubis), but the API is not: plain requests get JSON.</remarks>
public static class Endpoints
{
    public static readonly Uri Base = new("https://schedule.vstu.by/api/v1/schedule/");

    public const string Week = "week";

    public static string List(GroupList list) => list switch
    {
        GroupList.Daytime => "group/daytime",
        GroupList.Correspondence => "group/correspondence",
        GroupList.Master => "group/mag",
        GroupList.Retraining => "group/fpk",
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, null),
    };

    /// <summary>The group's classes, and for part-time groups their exams and credit tests too.</summary>
    public static string Schedule(int group) => $"group/{group}";

    /// <summary>
    /// The group's session («Расписание сессии»), in the same shape as <see cref="Schedule"/>. For part-time groups
    /// it repeats their schedule; for full-time groups it is empty until the session is published.
    /// </summary>
    public static string Session(int group) => $"group/exam/{group}";
}
