namespace Paraplan.Parsers.Vstu.Fetching;

/// <summary>What we know about every endpoint we have fetched: the history of its content hashes and when it was last seen.</summary>
public sealed class Manifest : Manifest<ManifestEntry>
{
    private Manifest(string path) : base(path)
    {
    }

    public static Manifest Load(string path) => new(path);

    public ManifestEntry? Find(string endpoint) => EntryOf(endpoint);

    /// <summary>Endpoints fetched in the most recent online run with their current content hash.</summary>
    public IReadOnlyList<(string Endpoint, string Sha256)> LatestRun() =>
        LatestRunEntries().Select(r => (r.Key, r.Entry.Latest!)).ToList();

    /// <summary>Records that <paramref name="endpoint"/> answered with content <paramref name="sha256"/>.</summary>
    public void Record(string endpoint, string sha256, DateTimeOffset now) => AddVersion(endpoint, sha256, now);
}
