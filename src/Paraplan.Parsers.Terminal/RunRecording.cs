namespace Paraplan.Parsers.Terminal;

/// <summary>
/// Keeps the result of every run that finishes while it is open, so a command that runs several parsers
/// can add them up at the end: <c>paraplan all</c>. Parsers need not know about it: <see cref="RunView.Finish"/> records.
/// </summary>
/// <remarks>
/// Open for the code that starts it and everything it calls, and nowhere else: tests running side by side
/// each see their own.
/// </remarks>
public sealed class RunRecording : IDisposable
{
    private static readonly AsyncLocal<RunRecording?> Current = new();

    private readonly Lock _lock = new();
    private readonly Dictionary<string, RunResult> _results = [];

    private RunRecording()
    {
    }

    /// <summary>Starts recording the runs that finish from here on, until disposed.</summary>
    public static RunRecording Start() => Current.Value = new RunRecording();

    /// <summary>The result of <paramref name="brand"/>'s latest run; null when it did not finish, as after Ctrl+C.</summary>
    public RunResult? ResultOf(Brand brand)
    {
        lock (_lock)
            return _results.GetValueOrDefault(brand.Slug);
    }

    internal static void Record(Brand brand, RunResult result)
    {
        if (Current.Value is not { } recording)
            return;

        lock (recording._lock)
            recording._results[brand.Slug] = result;
    }

    public void Dispose()
    {
        if (Current.Value == this)
            Current.Value = null;
    }
}
