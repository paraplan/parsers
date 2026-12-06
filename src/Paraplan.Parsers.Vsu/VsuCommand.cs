using System.CommandLine;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsu.Views;

namespace Paraplan.Parsers.Vsu;

/// <summary>The <c>paraplan vsu</c> command: the options every parser has, and nothing of its own.</summary>
public static class VsuCommand
{
    public static Brand Brand => VsuBrand.Brand;

    public static Command Create() => ParserCommand.Create(
        VsuBrand.Brand,
        "Downloads and parses the schedules of Vitebsk State University (vsu.by).",
        "downloaded files",
        (run, cancellationToken) =>
            new Pipeline(new VsuView(run.View), run.Data, run.Offline, run.From, run.Output).RunAsync(cancellationToken));
}
