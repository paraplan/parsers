using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paraplan.Parsers.Vstu.Fetching;

/// <summary>
/// What we know about every endpoint we have fetched: the history of its content hashes and when it was last seen.
/// Stored as JSON next to the archive.
/// </summary>
public sealed class Manifest
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;
    private readonly SortedDictionary<string, ManifestEntry> _entries;

    private Manifest(string path, SortedDictionary<string, ManifestEntry> entries) =>
        (_path, _entries) = (path, entries);

    public static Manifest Load(string path) =>
        new(path, File.Exists(path)
            ? JsonSerializer.Deserialize<SortedDictionary<string, ManifestEntry>>(File.ReadAllText(path), Json) ?? new()
            : new());

    public ManifestEntry? Find(string endpoint) => _entries.GetValueOrDefault(endpoint);

    /// <summary>
    /// Endpoints fetched in the most recent online run with their current content hash.
    /// A run takes a minute or two, so the run is everything seen within an hour of the latest sighting.
    /// </summary>
    public IReadOnlyList<(string Endpoint, string Sha256)> LatestRun()
    {
        if (_entries.Count == 0)
            return [];

        var cutoff = _entries.Values.Max(e => e.LastSeen) - TimeSpan.FromHours(1);
        return _entries
            .Where(e => e.Value.LastSeen >= cutoff && e.Value.Latest is not null)
            .Select(e => (e.Key, e.Value.Latest!))
            .ToList();
    }

    /// <summary>Records that <paramref name="endpoint"/> answered with content <paramref name="sha256"/>.</summary>
    public void Record(string endpoint, string sha256, DateTimeOffset now)
    {
        if (!_entries.TryGetValue(endpoint, out var entry))
            _entries[endpoint] = entry = new ManifestEntry { FirstSeen = now };

        entry.LastSeen = now;
        if (entry.History.LastOrDefault() != sha256)
        {
            entry.History.Add(sha256);
            entry.UpdatedAt = now;
        }
    }

    /// <summary>Writes the manifest atomically: a crash mid-write never leaves a broken file.</summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_entries, Json));
        File.Move(temp, _path, overwrite: true);
    }
}

public sealed class ManifestEntry
{
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>When the current content first came.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>SHA-256 of every distinct response, oldest first.</summary>
    public List<string> History { get; set; } = [];

    [JsonIgnore]
    public string? Latest => History.LastOrDefault();
}
