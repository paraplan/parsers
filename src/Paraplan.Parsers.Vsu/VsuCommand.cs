using System.CommandLine;
using System.Text;
using Paraplan.Parsers.Terminal;
using Paraplan.Parsers.Vsu.Views;

namespace Paraplan.Parsers.Vsu;

/// <summary>The <c>paraplan vsu</c> command: its options and how a run starts.</summary>
public static class VsuCommand
{
    public static Brand Brand => VsuBrand.Brand;

    public static Command Create()
    {
        var data = new Option<DirectoryInfo>("--data", "-d")
        {
            Description = "Directory with downloaded files and the manifest.",
            // Every parser in the repository keeps its downloads in a folder of its own under raw/.
            DefaultValueFactory = _ => new DirectoryInfo(Path.Combine(ParserInfo.RepositoryRoot(), "raw", "vsu")),
        };

        var offline = new Option<bool>("--offline")
        {
            Description = "Parse the files downloaded by the last run, without going online.",
        };

        var includePast = new Option<bool>("--include-past")
        {
            Description = "Keep the past. By default the output starts yesterday, so today is never cut off.",
        };

        var output = new Option<FileInfo?>("--output", "-o")
        {
            Description = "Write the parsed data to this JSON file.",
        };

        var plain = new Option<bool>("--plain")
        {
            Description = "Plain text: no colors, no progress redrawn. The default when the output is not a terminal or NO_COLOR is set.",
        };

        var command = new Command("vsu", "Downloads and parses the schedules of Vitebsk State University (vsu.by).")
        {
            data,
            offline,
            includePast,
            output,
            plain,
        };

        command.SetAction(async (result, cancellationToken) =>
        {
            // Box drawing and Cyrillic need UTF-8; some terminals (e.g. on Windows) default to another encoding.
            // Set before the view is created: it decides by the encoding whether the console can show Unicode.
            Console.OutputEncoding = Encoding.UTF8;

            var run = RunView.Create(VsuBrand.Brand, OutputModes.Detect(result.GetValue(plain)));
            var pipeline = new Pipeline(
                new VsuView(run), result.GetValue(data)!, result.GetValue(offline), result.GetValue(includePast), result.GetValue(output));

            try
            {
                return await pipeline.RunAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Ctrl+C: the pipeline has already saved the manifest, so what was downloaded is not fetched again.
                run.Interrupted("downloaded files and the manifest are kept");
                return 130;
            }
        });

        return command;
    }
}
