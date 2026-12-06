using System.CommandLine;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vstu.Views;

namespace Paraplan.Parsers.Vstu;

/// <summary>The <c>paraplan vstu</c> command: the options every parser has, and the pause between requests.</summary>
public static class VstuCommand
{
    public static Brand Brand => VstuBrand.Brand;

    public static Command Create()
    {
        var delay = new Option<int>("--delay")
        {
            Description = "Milliseconds to wait between requests.",
            DefaultValueFactory = _ => 200,
        };

        return ParserCommand.Create(
            VstuBrand.Brand,
            "Fetches and parses the schedules of Vitebsk State Technological University (schedule.vstu.by).",
            "fetched responses",
            (run, cancellationToken) => new Pipeline(
                new VstuView(run.View),
                run.Data,
                run.Offline,
                run.From,
                run.Output,
                TimeSpan.FromMilliseconds(Math.Max(0, run.Command.GetValue(delay)))).RunAsync(cancellationToken),
            delay);
    }
}
