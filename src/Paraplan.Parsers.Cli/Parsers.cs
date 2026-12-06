using System.CommandLine;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsce;
using Paraplan.Parsers.Vsu;
using Paraplan.Parsers.Vstu;

namespace Paraplan.Parsers.Cli;

/// <summary>A parser as the command sees it: how it presents itself and its subcommand.</summary>
internal sealed record ParserEntry(Brand Brand, Command Command);

internal static class Parsers
{
    /// <summary>Every parser, in the order <c>paraplan all</c> runs them and the menu lists them.</summary>
    public static IReadOnlyList<ParserEntry> All { get; } =
    [
        new(VsuCommand.Brand, VsuCommand.Create()),
        new(VstuCommand.Brand, VstuCommand.Create()),
        new(VsceCommand.Brand, VsceCommand.Create()),
    ];
}
