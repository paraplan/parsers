namespace Paraplan.Parsers.Terminal;

/// <summary>Lets a stage say how far it is. Safe to call from any thread.</summary>
public interface IStageProgress
{
    /// <summary>How many items the stage has, once it knows: the time left is estimated from it.</summary>
    void SetTotal(int total);

    /// <summary>What the stage is working on now, to show under its progress.</summary>
    void Show(string item);

    /// <summary>One more item is done.</summary>
    /// <param name="item">What it was, if the stage did not <see cref="Show"/> it before.</param>
    void Advance(string? item = null);
}

/// <summary>The progress of the running stage, with its speed and the time it has left.</summary>
internal sealed class StageProgress(string name, int? total, string unit, TimeProvider time) : IStageProgress
{
    private readonly long _started = time.GetTimestamp();
    private int _done;
    private int _total = total ?? -1;
    private string? _item;

    public string Name => name;

    /// <summary>What the stage counts: «files», «groups».</summary>
    public string Unit => unit;

    public int Done => Volatile.Read(ref _done);

    public int? Total => Volatile.Read(ref _total) is var known and >= 0 ? known : null;

    public string? Item => Volatile.Read(ref _item);

    public TimeSpan Elapsed => time.GetElapsedTime(_started);

    /// <summary>Items per second, once there is enough to tell.</summary>
    public double? Rate => Done > 0 && Elapsed.TotalSeconds >= 0.5 ? Done / Elapsed.TotalSeconds : null;

    /// <summary>The time left at the current speed; null until a few items are done or when the total is unknown.</summary>
    public TimeSpan? Remaining => Total is { } all && all > Done && Done >= 2 && Rate is { } rate
        ? TimeSpan.FromSeconds((all - Done) / rate)
        : null;

    public void SetTotal(int total) => Volatile.Write(ref _total, total);

    public void Show(string item) => Volatile.Write(ref _item, item);

    public void Advance(string? item = null)
    {
        Interlocked.Increment(ref _done);
        if (item is not null)
            Volatile.Write(ref _item, item);
    }

    /// <summary>«61/96 files · 4.8 files/s · ≈ 7 s left»; without the total, «61 files».</summary>
    public string Counts()
    {
        var parts = new List<string> { Total is { } all ? $"{Done}/{all} {Unit}" : $"{Done} {Unit}" };
        if (Rate is { } rate)
            parts.Add($"{Theme.Rate(rate)} {Unit}/s");
        if (Remaining is { } left)
            parts.Add($"≈ {Theme.Remaining(left)} left");
        return string.Join($" {Theme.Dot} ", parts);
    }
}
