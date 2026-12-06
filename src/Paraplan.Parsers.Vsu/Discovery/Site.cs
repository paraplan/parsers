namespace Paraplan.Parsers.Vsu.Discovery;

public static class Site
{
    public static readonly Uri Root = new("https://www.vsu.by/");

    /// <summary>The «Расписание занятий и экзаменов» page that links to every faculty schedule page.</summary>
    public static readonly Uri ScheduleIndex = new(Root, "studentam/raspisanie-zanyatij.html");

    public static bool Owns(Uri url) =>
        url.Host.Equals("www.vsu.by", StringComparison.OrdinalIgnoreCase) ||
        url.Host.Equals("vsu.by", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A page does not look as expected — most likely the site layout has changed.</summary>
/// <remarks><see cref="Exception.Message"/> names the page; <see cref="Reason"/> is what is wrong with it.</remarks>
public sealed class LayoutChangedException(Uri page, string reason) : Exception($"{page}: {reason}")
{
    public Uri Page { get; } = page;

    /// <summary>What is wrong, without the page: for where the page is already shown next to it.</summary>
    public string Reason { get; } = reason;
}
