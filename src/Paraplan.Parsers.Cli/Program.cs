using System.CommandLine;
using System.Text;
using Paraplan.Parsers.Cli;

// Box drawing and Cyrillic need UTF-8; some terminals (e.g. on Windows) default to another encoding.
// Set before any output: the menu and every parser's view decide by the encoding whether the console can show Unicode.
Console.OutputEncoding = Encoding.UTF8;

var root = new RootCommand("Downloads and parses the schedules of universities for Paraplan.");
foreach (var parser in Parsers.All)
    root.Subcommands.Add(parser.Command);
root.Subcommands.Add(AllCommand.Create());

if (args.Length == 0 && Menu.Available)
    args = Menu.Ask(root);

return await root.Parse(args).InvokeAsync();
