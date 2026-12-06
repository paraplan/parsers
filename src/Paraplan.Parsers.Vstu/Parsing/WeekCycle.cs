namespace Paraplan.Parsers.Vstu.Parsing;

/// <summary>
/// The four-week cycle the schedule runs on: weeks 1 and 3 are «числитель», 2 and 4 are «знаменатель».
/// The API tells the number of the current week only, so every other week is counted from it.
/// </summary>
/// <param name="Date">A day of the week whose number is known: today on the server, see <c>/schedule/week</c>.</param>
/// <param name="Number">The number of that week, 1 to 4.</param>
/// <remarks>
/// Part-time groups have one-day rules that name their week too, so a miscount shows up as many of them falling
/// in weeks they exclude, see <see cref="Parser"/>. On real data every one of them matches.
/// </remarks>
public sealed record WeekCycle(DateOnly Date, int Number)
{
    public const int Length = 4;

    /// <summary>The cycle from the API's current week, or null when its number is not 1 to 4.</summary>
    public static WeekCycle? From(Api.ApiWeek week) =>
        int.TryParse(week.NumberOfWeek, out var number) && number is >= 1 and <= Length
            ? new WeekCycle(week.Date, number)
            : null;

    /// <summary>The number of the week <paramref name="date"/> is in, 1 to 4.</summary>
    public int NumberOf(DateOnly date)
    {
        var weeks = (MondayOf(date).DayNumber - MondayOf(Date).DayNumber) / 7;
        return ((Number - 1 + weeks) % Length + Length) % Length + 1;
    }

    /// <summary>0 for Monday to 6 for Sunday, as the API counts days.</summary>
    public static int DayIndex(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-DayIndex(date));

    /// <summary>Whether a rule with <paramref name="weekType"/> applies in week <paramref name="number"/>; null for an unknown week type.</summary>
    /// <remarks>The same rules as the site's own page.</remarks>
    public static bool? Matches(string weekType, int number) => weekType.Trim() switch
    {
        "Всегда" => true,
        "Числитель" => number is 1 or 3,
        "Знаменатель" => number is 2 or 4,
        "Первая" => number == 1,
        "Вторая" => number == 2,
        "Третья" => number == 3,
        "Четвертая" or "Четвёртая" => number == 4,
        _ => null,
    };
}
