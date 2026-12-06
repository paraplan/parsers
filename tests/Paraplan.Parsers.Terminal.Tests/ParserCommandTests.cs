using System.CommandLine;
using Spectre.Console;

namespace Paraplan.Parsers.Terminal.Tests;

public class ParserCommandTests
{
    private static readonly Brand Brand = new("test", "TEST", "Test University", "[ TEST ]", Color.Blue, "1.2.3");

    [Fact]
    public async Task Gives_the_run_its_options()
    {
        ParserRun? given = null;
        var delay = new Option<int>("--delay");
        var command = ParserCommand.Create(Brand, "Tests.", "downloaded files", (run, _) =>
        {
            given = run;
            return Task.FromResult(0);
        }, delay);

        var exit = await command.Parse(["--data", "somewhere", "--offline", "--include-past", "-o", "out.json", "--delay", "5", "--plain"])
            .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, exit);
        Assert.NotNull(given);
        Assert.Equal("somewhere", given.Data.Name);
        Assert.True(given.Offline);
        Assert.Null(given.From);
        Assert.Equal("out.json", given.Output?.Name);
        Assert.Equal(5, given.Command.GetValue(delay));
        Assert.Equal(OutputMode.Plain, given.View.Mode);
    }

    [Fact]
    public async Task Starts_yesterday_and_keeps_downloads_under_raw_by_default()
    {
        ParserRun? given = null;
        var command = ParserCommand.Create(Brand, "Tests.", "downloaded files", (run, _) =>
        {
            given = run;
            return Task.FromResult(0);
        });

        await command.Parse(["--plain"]).InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(given);
        Assert.False(given.Offline);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), given.From);
        Assert.Equal(Path.Combine("raw", "test"), Path.GetRelativePath(Path.GetDirectoryName(given.Data.Parent!.FullName)!, given.Data.FullName));
    }

    [Fact]
    public async Task Ctrl_C_ends_the_run_with_its_exit_code()
    {
        using var stopped = new CancellationTokenSource();
        var command = ParserCommand.Create(Brand, "Tests.", "downloaded files", async (_, cancellationToken) =>
        {
            await stopped.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return 0;
        });

        var exit = await command.Parse(["--plain"]).InvokeAsync(cancellationToken: stopped.Token);

        Assert.Equal(ParserCommand.Interrupted, exit);
    }

    [Fact]
    public void Passes_on_the_switches_given()
    {
        var switches = new RunSwitches("Offline.");
        var command = new Command("all");
        foreach (var option in switches.All)
            command.Options.Add(option);

        Assert.Equal(["--offline", "--plain"], switches.Given(command.Parse(["--plain", "--offline"])));
        Assert.Empty(switches.Given(command.Parse([])));
    }
}
