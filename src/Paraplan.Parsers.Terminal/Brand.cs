using Spectre.Console;

namespace Paraplan.Parsers.Terminal;

/// <summary>How a parser presents itself at the start of every run.</summary>
/// <param name="Slug">«vsu»: the parser's folder, label and artifact name.</param>
/// <param name="Name">«VSU».</param>
/// <param name="Title">«Vitebsk State University».</param>
/// <param name="Logo">ASCII art, generated once with figlet (font "ANSI Shadow").</param>
/// <param name="Color">
/// One of the terminal's own 16 colors, never an exact shade: the user's theme picks it, so it stays readable
/// on a light background and on a dark one alike.
/// </param>
/// <param name="Version">The parser's version, without the commit hash.</param>
public sealed record Brand(string Slug, string Name, string Title, string Logo, Color Color, string Version);
