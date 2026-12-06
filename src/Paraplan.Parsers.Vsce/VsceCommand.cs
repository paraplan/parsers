using System.CommandLine;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsce.Api;
using Paraplan.Parsers.Vsce.Views;

namespace Paraplan.Parsers.Vsce;

/// <summary>
/// The <c>paraplan vsce</c> command: the options every parser has, the pause between requests and how far ahead to ask.
/// The API key comes from the environment only, never the command line, where it would show in the process list.
/// </summary>
public static class VsceCommand
{
    public static Brand Brand => VsceBrand.Brand;

    public static Command Create()
    {
        var delay = new Option<int>("--delay")
        {
            Description = "Milliseconds to wait between requests.",
            DefaultValueFactory = _ => 300,
        };
        var daysAhead = new Option<int>("--days-ahead")
        {
            Description = "How many days after today to ask for.",
            DefaultValueFactory = _ => 14,
        };

        return ParserCommand.Create(
            VsceBrand.Brand,
            "Fetches and parses the schedules of Vitebsk State College of Electrical Engineering " +
            $"(the export of its schedule system; the API key is read from {Endpoints.ApiKeyVariable}).",
            "fetched days",
            (run, cancellationToken) => new Pipeline(
                new VsceView(run.View),
                run.Data,
                run.Offline,
                run.From,
                run.Output,
                TimeSpan.FromMilliseconds(Math.Max(0, run.Command.GetValue(delay))),
                run.Command.GetValue(daysAhead),
                Environment.GetEnvironmentVariable(Endpoints.ApiKeyVariable)).RunAsync(cancellationToken),
            delay,
            daysAhead);
    }
}
