using Spectre.Console;

namespace Paraplan.Parsers.Terminal;

/// <summary>Symbols, colors and number formats every parser shows runs with, so all of them look and read alike.</summary>
/// <remarks>
/// Colors are the terminal's own 16, which its theme adapts to its background. Bright blue and cyan are kept for
/// parsers' brands; the dark variants of green and yellow read well on both light and dark themes.
/// </remarks>
public static class Theme
{
    public const string Done = "✓";
    public const string Failed = "✗";
    public const string Warning = "⚠";
    public const string Pending = "○";
    public const string Stage = "▸";
    public const string Retry = "↻";
    public const string Slow = "◷";
    public const string Kept = "⟲";
    public const string Arrow = "→";
    public const string Bullet = "•";
    public const string Dot = "·";
    public const string Total = "Σ";

    public static readonly Color Success = Color.Green;
    public static readonly Color Caution = Color.Olive;
    public static readonly Color Error = Color.Red;
    public static readonly Color Muted = Color.Grey;

    /// <summary>«850 ms», «3.8 s», «2 m 05 s».</summary>
    public static string Elapsed(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 1 ? $"{elapsed.TotalMilliseconds:0} ms"
        : elapsed.TotalMinutes < 1 ? $"{elapsed.TotalSeconds:0.0} s"
        : $"{(int)elapsed.TotalMinutes} m {elapsed.Seconds:00} s";

    /// <summary>«7 s», «2 m 05 s»: whole seconds, an estimate is not more precise than that.</summary>
    public static string Remaining(TimeSpan remaining) =>
        remaining.TotalMinutes < 1 ? $"{Math.Ceiling(remaining.TotalSeconds):0} s"
        : $"{(int)remaining.TotalMinutes} m {remaining.Seconds:00} s";

    /// <summary>«4.8», «12»: one decimal while it matters.</summary>
    public static string Rate(double perSecond) => perSecond >= 10 ? $"{perSecond:0}" : $"{perSecond:0.0}";

    /// <summary>«1 error», «3 errors»; «1 class», «3 classes» with <paramref name="plural"/>.</summary>
    public static string Count(int count, string noun, string? plural = null) =>
        count == 1 ? $"1 {noun}" : $"{count} {plural ?? noun + "s"}";

    /// <summary>Markup for <paramref name="text"/> in <paramref name="color"/>, escaped.</summary>
    public static string Paint(string text, Color color) => $"[{color.ToMarkup()}]{Markup.Escape(text)}[/]";

    /// <summary>Cuts <paramref name="text"/> to <paramref name="length"/> characters with an ellipsis.</summary>
    public static string Shorten(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";
}
