using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paraplan.Parsers.Common;

/// <summary>
/// What a parser knows about every source it has fetched, by key (a file URL, an API endpoint): when it was seen
/// and the history of its content hashes, whose content the <see cref="Archive"/> keeps. Stored as JSON next to the archive.
/// </summary>
/// <remarks>A parser derives its own manifest to name the keys in its terms and to keep more about each source.</remarks>
/// <typeparam name="TEntry">What is kept about one source.</typeparam>
public abstract class Manifest<TEntry> where TEntry : ManifestEntry, new()
{
    /// <summary>Sources seen within this time of the latest sighting belong to the same run.</summary>
    private static readonly TimeSpan RunLength = TimeSpan.FromHours(1);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;
    private readonly SortedDictionary<string, TEntry> _entries;

    /// <summary>Reads the manifest at <paramref name="path"/>; empty when there is none yet.</summary>
    protected Manifest(string path)
    {
        _path = path;
        _entries = File.Exists(path)
            ? JsonSerializer.Deserialize<SortedDictionary<string, TEntry>>(File.ReadAllText(path), Json) ?? new()
            : new();
    }

    protected TEntry? EntryOf(string key) => _entries.GetValueOrDefault(key);

    /// <summary>
    /// Sources seen in the most recent online run that have content. A run takes minutes,
    /// so the run is everything seen within an hour of the latest sighting.
    /// </summary>
    protected IReadOnlyList<(string Key, TEntry Entry)> LatestRunEntries()
    {
        if (_entries.Count == 0)
            return [];

        var cutoff = _entries.Values.Max(e => e.LastSeen) - RunLength;
        return _entries
            .Where(e => e.Value.LastSeen >= cutoff && e.Value.Latest is not null)
            .Select(e => (e.Key, e.Value))
            .ToList();
    }

    /// <summary>Records that the source is still there, adding it if it is new.</summary>
    protected TEntry Touch(string key, DateTimeOffset now)
    {
        if (!_entries.TryGetValue(key, out var entry))
            _entries[key] = entry = new TEntry { FirstSeen = now };

        entry.LastSeen = now;
        return entry;
    }

    /// <summary>Records that the source has content <paramref name="sha256"/> now, adding it if it is new.</summary>
    protected TEntry AddVersion(string key, string sha256, DateTimeOffset now)
    {
        var entry = Touch(key, now);
        if (entry.Latest != sha256)
        {
            entry.History.Add(sha256);
            entry.UpdatedAt = now;
        }

        return entry;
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

/// <summary>What a <see cref="Manifest{TEntry}"/> keeps about every source.</summary>
public class ManifestEntry
{
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>When the current content first came; unset in manifests written before it was tracked.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>SHA-256 of every distinct version, oldest first.</summary>
    public List<string> History { get; set; } = [];

    /// <summary>SHA-256 of the current version.</summary>
    [JsonIgnore]
    public string? Latest => History.LastOrDefault();
}
