namespace Paraplan.Parsers.Common.Tests;

public sealed class ManifestTests : IDisposable
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 30, 5, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _dir = new();

    [Fact]
    public void Keeps_each_distinct_version_once()
    {
        var manifest = NewManifest();

        manifest.Version("week", "aaa", Monday);
        manifest.Version("week", "aaa", Monday.AddDays(1));
        manifest.Version("week", "bbb", Monday.AddDays(2));

        var entry = manifest.Entry("week")!;
        Assert.Equal(["aaa", "bbb"], entry.History);
        Assert.Equal("bbb", entry.Latest);
        Assert.Equal(Monday, entry.FirstSeen);
        Assert.Equal(Monday.AddDays(2), entry.UpdatedAt);
        Assert.Equal(Monday.AddDays(2), entry.LastSeen);
    }

    [Fact]
    public void Touching_a_source_changes_no_version()
    {
        var manifest = NewManifest();
        manifest.Version("week", "aaa", Monday);

        manifest.Seen("week", Monday.AddDays(1));

        var entry = manifest.Entry("week")!;
        Assert.Equal(Monday, entry.UpdatedAt);
        Assert.Equal(Monday.AddDays(1), entry.LastSeen);
    }

    [Fact]
    public void The_latest_run_is_what_was_seen_within_an_hour_of_the_last_sighting()
    {
        var manifest = NewManifest();
        manifest.Version("gone", "old", Monday);
        manifest.Version("first", "aaa", Monday.AddDays(1));
        manifest.Version("last", "bbb", Monday.AddDays(1).AddMinutes(50));
        manifest.Seen("no-content", Monday.AddDays(1).AddMinutes(55));

        Assert.Equal(["first", "last"], manifest.Latest().Select(r => r.Key));
    }

    [Fact]
    public void Survives_save_and_load_with_the_parser_s_own_fields()
    {
        var manifest = NewManifest();
        manifest.Version("файл", "aaa", Monday).Note = "Расписание";
        manifest.Save();

        var entry = NewManifest().Entry("файл")!;

        Assert.Equal("aaa", entry.Latest);
        Assert.Equal("Расписание", entry.Note);
        Assert.Equal(Monday, entry.FirstSeen);
        Assert.Contains("Расписание", File.ReadAllText(Path.Combine(_dir.Path, "manifest.json"))); // Cyrillic kept readable.
    }

    [Fact]
    public void Starts_empty_without_a_file()
    {
        Assert.Empty(NewManifest().Latest());
    }

    private TestManifest NewManifest() => new(Path.Combine(_dir.Path, "manifest.json"));

    public void Dispose() => _dir.Dispose();

    private sealed class TestEntry : ManifestEntry
    {
        public string? Note { get; set; }
    }

    private sealed class TestManifest(string path) : Manifest<TestEntry>(path)
    {
        public TestEntry? Entry(string key) => EntryOf(key);
        public TestEntry Seen(string key, DateTimeOffset now) => Touch(key, now);
        public TestEntry Version(string key, string sha256, DateTimeOffset now) => AddVersion(key, sha256, now);
        public IReadOnlyList<(string Key, TestEntry Entry)> Latest() => LatestRunEntries();
    }
}
