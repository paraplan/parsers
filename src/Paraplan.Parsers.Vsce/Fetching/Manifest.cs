namespace Paraplan.Parsers.Vsce.Fetching;

/// <summary>What we know about every day we have fetched: the history of its content hashes and when it was last seen.</summary>
public sealed class Manifest : Manifest<ManifestEntry>
{
    private Manifest(string path) : base(path)
    {
    }

    public static Manifest Load(string path) => new(path);

    /// <param name="day">The day's key, «2026-12-07».</param>
    public ManifestEntry? Find(string day) => EntryOf(day);

    /// <summary>Days fetched in the most recent online run with their current content hash.</summary>
    public IReadOnlyList<(string Day, string Sha256)> LatestRun() =>
        LatestRunEntries().Select(r => (r.Key, r.Entry.Latest!)).ToList();

    /// <summary>Records that <paramref name="day"/> answered with content <paramref name="sha256"/>.</summary>
    public void Record(string day, string sha256, DateTimeOffset now) => AddVersion(day, sha256, now);
}
