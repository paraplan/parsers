using System.CommandLine;
using System.Text;
using Paraplan.Parsers.Vstu;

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

var root = new RootCommand("Fetches and parses the schedules of Vitebsk State Technological University (schedule.vstu.by).")
{
    data,
    offline,
    includePast,
    output,
    delay,
};

root.SetAction((result, cancellationToken) =>
{
    // Cyrillic needs UTF-8; some terminals (e.g. on Windows) default to another encoding.
    Console.OutputEncoding = Encoding.UTF8;

    var pipeline = new Pipeline(
        new Log(),
        result.GetValue(data)!,
        result.GetValue(offline),
        result.GetValue(includePast),
        result.GetValue(output),
        TimeSpan.FromMilliseconds(Math.Max(0, result.GetValue(delay))));
    return pipeline.RunAsync(cancellationToken);
});

return await root.Parse(args).InvokeAsync();
