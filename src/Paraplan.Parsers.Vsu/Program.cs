using System.CommandLine;
using System.Text;
using Paraplan.Parsers.Vsu;
using Paraplan.Parsers.Vsu.Views;
using Spectre.Console;

var data = new Option<DirectoryInfo>("--data", "-d")
{
    Description = "Directory with downloaded files and the manifest.",
    // Every parser in the repository keeps its downloads in a folder of its own under raw/.
    DefaultValueFactory = _ => new DirectoryInfo(Path.Combine(RepositoryRoot(), "raw", "vsu")),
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
    Description = "Plain lines instead of progress bars and tables. The default when the output is not a terminal.",
};

var root = new RootCommand("Downloads and parses the schedules of Vitebsk State University (vsu.by).")
{
    data,
    offline,
    includePast,
    output,
    plain,
};

root.SetAction((result, cancellationToken) =>
{
    // Box drawing and Cyrillic need UTF-8; some terminals (e.g. on Windows) default to another encoding.
    Console.OutputEncoding = Encoding.UTF8;

    // Progress bars and tables only where a person watches: CI logs and pipes get plain lines.
    IView view = result.GetValue(plain) || !AnsiConsole.Profile.Capabilities.Interactive
        ? new PlainView()
        : new TerminalView();

    var pipeline = new Pipeline(
        view, result.GetValue(data)!, result.GetValue(offline), result.GetValue(includePast), result.GetValue(output));
    return pipeline.RunAsync(cancellationToken);
});

return await root.Parse(args).InvokeAsync();

// The directory with the .slnx file, so Rider and `dotnet run` share one raw/vsu/ no matter where they start.
static string RepositoryRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (dir.EnumerateFiles("*.slnx").Any())
            return dir.FullName;
    }

    return Environment.CurrentDirectory;
}
