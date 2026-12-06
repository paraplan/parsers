using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Fetching;

/// <summary>
/// What we know about every file URL we have seen: its ETag for conditional requests, where it was linked
/// and the history of its content hashes.
/// </summary>
public sealed class Manifest : Manifest<FileEntry>
{
    private Manifest(string path) : base(path)
    {
    }

    public static Manifest Load(string path) => new(path);

    public FileEntry? Find(Uri url) => EntryOf(url.AbsoluteUri);

    /// <summary>Files seen in the most recent online run, described as they were then, with their current content hash.</summary>
    public IReadOnlyList<(ScheduleFile File, string Sha256, DateTimeOffset Published)> LatestRun() =>
        LatestRunEntries()
            .Select(r => (ToFile(r.Key, r.Entry), r.Entry.Latest!, r.Entry.Published))
            .ToList();

    private static ScheduleFile ToFile(string url, FileEntry entry) => new(
        Faculty.Of(entry.Faculty, entry.FacultyName.Length > 0 ? entry.FacultyName : entry.Faculty),
        entry.Title,
        new Uri(url),
        entry.Kind);

    /// <summary>Records that <paramref name="file"/> was downloaded, with its current ETag, Last-Modified and content hash.</summary>
    public void Record(ScheduleFile file, string? etag, DateTimeOffset? lastModified, string sha256, DateTimeOffset now)
    {
        var entry = Describe(AddVersion(file.Url.AbsoluteUri, sha256, now), file);
        entry.ETag = etag;
        entry.LastModified = lastModified;
    }

    /// <summary>Records that <paramref name="file"/> is still on the site, without new content.</summary>
    public FileEntry Touch(ScheduleFile file, DateTimeOffset now) => Describe(Touch(file.Url.AbsoluteUri, now), file);

    /// <summary>The file as the site links it now: a link may move to another page or get another title.</summary>
    private static FileEntry Describe(FileEntry entry, ScheduleFile file)
    {
        entry.Faculty = file.Faculty.Slug;
        entry.FacultyName = file.Faculty.Name;
        entry.Title = file.Title;
        entry.Kind = file.Kind;
        return entry;
    }
}

public sealed class FileEntry : ManifestEntry
{
    public string Faculty { get; set; } = "";
    public string FacultyName { get; set; } = "";
    public string Title { get; set; } = "";
    public ScheduleKind Kind { get; set; }
    public string? ETag { get; set; }

    /// <summary>When the file was last changed on the server, from its <c>Last-Modified</c> header.</summary>
    public DateTimeOffset? LastModified { get; set; }

    /// <summary>
    /// When the current version was published: the server's date if it gave one, otherwise when we first saw the version.
    /// Ours can be weeks late: a file uploaded in October is "new" to a fresh archive in December.
    /// </summary>
    [JsonIgnore]
    public DateTimeOffset Published => LastModified ?? (UpdatedAt != default ? UpdatedAt : FirstSeen);
}
