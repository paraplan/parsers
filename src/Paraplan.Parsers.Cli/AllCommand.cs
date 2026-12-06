using System.CommandLine;
using System.Diagnostics;
using Paraplan.Parsers.Terminal;
using Spectre.Console;
using static Paraplan.Parsers.Terminal.Theme;

namespace Paraplan.Parsers.Cli;

/// <summary><c>paraplan all</c>: every parser in turn, then a line for each.</summary>
internal static class AllCommand
{
    public static Command Create()
    {
        // Only options every parser has, so they can be passed on to each.
        var offline = new Option<bool>("--offline") { Description = "Parse what the last runs downloaded, without going online." };
        var includePast = new Option<bool>("--include-past") { Description = "Keep the past. By default the output starts yesterday." };
        var plain = new Option<bool>("--plain") { Description = "Plain text: no colors, no progress redrawn." };

        var command = new Command("all", "Runs every parser, one after another.") { offline, includePast, plain };
        command.SetAction(async (result, cancellationToken) =>
        {
            string[] flags =
            [
                .. result.GetValue(offline) ? ["--offline"] : Array.Empty<string>(),
                .. result.GetValue(includePast) ? ["--include-past"] : Array.Empty<string>(),
                .. result.GetValue(plain) ? ["--plain"] : Array.Empty<string>(),
            ];

            var results = new List<(Brand Brand, int Exit, TimeSpan Elapsed)>();
            foreach (var parser in Parsers.All)
            {
                var started = Stopwatch.GetTimestamp();
                var exit = await parser.Command.Parse(flags).InvokeAsync(cancellationToken: cancellationToken);
                results.Add((parser.Brand, exit, Stopwatch.GetElapsedTime(started)));

                // Ctrl+C stops the whole run, not just the parser it caught.
                if (exit == 130)
                    return exit;
            }

            Overview(results, OutputModes.Detect(result.GetValue(plain)));
            return results.Max(r => r.Exit);
        });

        return command;
    }

    /// <summary>
    /// <code>
    ///  ✓ VSU    14.3 s
    ///  ✗ VSTU   1 m 13 s · exit code 1
    /// </code>
    /// </summary>
    private static void Overview(IReadOnlyList<(Brand Brand, int Exit, TimeSpan Elapsed)> results, OutputMode mode)
    {
        var width = results.Max(r => r.Brand.Name.Length) + 2;
        Console.WriteLine();
        foreach (var (brand, exit, elapsed) in results)
        {
            var ok = exit == 0;
            var symbol = ok ? Theme.Done : Failed;
            var note = ok ? Elapsed(elapsed) : $"{Elapsed(elapsed)} {Dot} exit code {exit}";
            if (mode == OutputMode.Plain)
                Console.WriteLine($" {symbol} {brand.Name.PadRight(width)} {note}");
            else
                AnsiConsole.MarkupLine($" {Paint(symbol, ok ? Success : Error)} {Paint(brand.Name.PadRight(width), brand.Color)} {Paint(note, Muted)}");
        }
    }
}
