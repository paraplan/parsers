using System.CommandLine;
using System.Text;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vstu.Views;

namespace Paraplan.Parsers.Vstu;

/// <summary>The <c>paraplan vstu</c> command: its options and how a run starts.</summary>
public static class VstuCommand
{
    public static Brand Brand => VstuBrand.Brand;

    public static Command Create()
    {
        var data = new Option<DirectoryInfo>("--data", "-d")
        {
            Description = "Directory with fetched responses and the manifest.",
            // Every parser in the repository keeps its downloads in a folder of its own under raw/.
            DefaultValueFactory = _ => new DirectoryInfo(Path.Combine(ParserInfo.RepositoryRoot(), "raw", "vstu")),
        };

        var offline = new Option<bool>("--offline")
        {
            Description = "Parse the responses fetched by the last run, without going online.",
        };

        var includePast = new Option<bool>("--include-past")
        {
            Description = "Keep the past. By default the output starts yesterday, so today is never cut off.",
        };

        var output = new Option<FileInfo?>("--output", "-o")
        {
            Description = "Write the parsed data to this JSON file.",
        };

        var delay = new Option<int>("--delay")
        {
            Description = "Milliseconds to wait between requests.",
            DefaultValueFactory = _ => 200,
        };

        var plain = new Option<bool>("--plain")
        {
            Description = "Plain text: no colors, no progress redrawn. The default when the output is not a terminal or NO_COLOR is set.",
        };

        var command = new Command("vstu", "Fetches and parses the schedules of Vitebsk State Technological University (schedule.vstu.by).")
        {
            data,
            offline,
            includePast,
            output,
            delay,
            plain,
        };

        command.SetAction(async (result, cancellationToken) =>
        {
            // Box drawing and Cyrillic need UTF-8; some terminals (e.g. on Windows) default to another encoding.
            // Set before the view is created: it decides by the encoding whether the console can show Unicode.
            Console.OutputEncoding = Encoding.UTF8;

            var run = RunView.Create(VstuBrand.Brand, OutputModes.Detect(result.GetValue(plain)));
            var pipeline = new Pipeline(
                new VstuView(run),
                result.GetValue(data)!,
                result.GetValue(offline),
                result.GetValue(includePast),
                result.GetValue(output),
                TimeSpan.FromMilliseconds(Math.Max(0, result.GetValue(delay))));

            try
            {
                return await pipeline.RunAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Ctrl+C: the pipeline has already saved the manifest, so what was fetched is kept.
                run.Interrupted("fetched responses and the manifest are kept");
                return 130;
            }
        });

        return command;
    }
}
