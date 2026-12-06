namespace Paraplan.Parsers.Common;

/// <summary>Which days the parsed data covers.</summary>
public static class OutputPeriod
{
    /// <summary>
    /// The first day of the output: yesterday by default, null to keep the past. A day of margin instead of a time zone:
    /// wherever the parser runs, today at the institution is never cut off.
    /// </summary>
    public static DateOnly? Start(bool includePast, TimeProvider? time = null) =>
        includePast ? null : DateOnly.FromDateTime((time ?? TimeProvider.System).GetUtcNow().UtcDateTime).AddDays(-1);
}
