using System.CommandLine;
using System.Reflection;
using Paraplan.Parsers.Terminal;
using Spectre.Console;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Cli;

/// <summary>
/// <c>paraplan</c> with nothing after it, at a terminal: asks which parser to run and how, then runs the same command
/// line that could have been typed, and shows it, so next time it can be.
/// </summary>
internal static class Menu
{
    /// <summary>Only where someone can answer: not in CI, not in a pipe.</summary>
    public static bool Available =>
        !Console.IsInputRedirected && OutputModes.Detect(plain: false) == OutputMode.Live;

    public static string[] Ask(RootCommand root)
    {
        var console = AnsiConsole.Console;
        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.0.0";
        console.WriteLine();
        console.MarkupLine($" [bold]Paraplan[/] {Paint($"{Dot} schedule parsers {Dot} v{version}", Muted)}");
        console.WriteLine();

        var choices = Parsers.All
            .Select(p => new Choice(p.Command.Name, $"{Paint(p.Brand.Name.PadRight(6), p.Brand.Color)} {Markup.Escape(p.Brand.Title)}"))
            .Append(new Choice("all", $"{"All".PadRight(6)} {Paint("every parser, one after another", Muted)}"))
            .ToList();
        var name = console.Prompt(new SelectionPrompt<Choice>()
            .Title("Which parser?")
            .HighlightStyle(new Style(decoration: Decoration.Bold))
            .UseConverter(c => c.Label)
            .AddChoices(choices)).Name;
        var command = root.Subcommands.Single(c => c.Name == name);

        // Switches as checkboxes. --plain is left out: whoever answers the menu is at a terminal.
        var switches = command.Options.OfType<Option<bool>>().Where(o => o.Name != "--plain").ToList();
        var chosen = switches.Count == 0 ? [] : console.Prompt(new MultiSelectionPrompt<Option<bool>>()
            .Title("Options?")
            .NotRequired()
            .InstructionsText(Paint("space to toggle, enter to go on", Muted))
            .UseConverter(o => $"{Markup.Escape(o.Name)} {Paint(o.Description ?? "", Muted)}")
            .AddChoices(switches));

        List<string> args = [name, .. chosen.Select(o => o.Name)];
        if (command.Options.Any(o => o.Name == "--output"))
        {
            var output = console.Prompt(new TextPrompt<string>($"JSON output file {Paint("(enter to skip)", Muted)}")
                .AllowEmpty());
            if (!string.IsNullOrWhiteSpace(output))
                args.AddRange(["--output", output.Trim()]);
        }

        console.MarkupLine(Paint($"{Arrow} paraplan {string.Join(' ', args.Select(Quote))}", Muted));
        return [.. args];
    }

    private sealed record Choice(string Name, string Label);

    private static string Quote(string arg) => arg.Contains(' ') ? $"\"{arg}\"" : arg;
}
