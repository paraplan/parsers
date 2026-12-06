using Spectre.Console;

namespace Paraplan.Parsers.Terminal.Tests;

public class RunRecordingTests
{
    private static readonly Brand Brand = new("test", "TEST", "Test University", "[ TEST ]", Color.Blue, "1.2.3");

    [Fact]
    public async Task Keeps_the_result_a_run_finishes_with()
    {
        using var recording = RunRecording.Start();
        var result = new RunResult([], "12 groups", TimeSpan.FromSeconds(1), Totals: new RunTotals(12, 40, 120, 3));

        // As a parser does: on its own async flow, under the code that started the recording.
        await Task.Run(() => Finish(result), TestContext.Current.CancellationToken);

        Assert.Same(result, recording.ResultOf(Brand));
    }

    [Fact]
    public void Knows_nothing_of_a_run_that_did_not_finish()
    {
        using var recording = RunRecording.Start();

        Assert.Null(recording.ResultOf(Brand));
    }

    [Fact]
    public void Records_nothing_once_disposed()
    {
        var recording = RunRecording.Start();
        recording.Dispose();

        Finish(new RunResult([], "12 groups", TimeSpan.FromSeconds(1)));

        Assert.Null(recording.ResultOf(Brand));
    }

    [Fact]
    public void Totals_add_up()
    {
        Assert.Equal(new RunTotals(382, 11704, 36574, 81), new RunTotals(284, 2274, 6976, 2) + new RunTotals(98, 9430, 29598, 79));
    }

    private static void Finish(RunResult result)
    {
        using var output = new StringWriter();
        new RunView(Brand, OutputMode.Plain, RunView.CreateConsole(OutputMode.Plain, output), TextWriter.Null, github: null, TimeProvider.System)
            .Finish(result);
    }
}
