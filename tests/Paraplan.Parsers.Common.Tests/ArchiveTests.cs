using System.Text;

namespace Paraplan.Parsers.Common.Tests;

public sealed class ArchiveTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    [Fact]
    public async Task Stores_file_under_its_hash()
    {
        var stored = await new Archive(_dir.Path).PutAsync(Content("hello"), ".xlsx", TestContext.Current.CancellationToken);

        // SHA-256 of "hello".
        Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", stored.Sha256);
        Assert.EndsWith(Path.Combine("objects", "2c", stored.Sha256 + ".xlsx"), stored.Path);
        Assert.Equal("hello", await File.ReadAllTextAsync(stored.Path, TestContext.Current.CancellationToken));
        Assert.True(stored.IsNew);
    }

    [Fact]
    public async Task Stores_identical_content_once()
    {
        var archive = new Archive(_dir.Path);

        var first = await archive.PutAsync(Content("same"), ".xlsx", TestContext.Current.CancellationToken);
        var second = await archive.PutAsync(Content("same"), ".xlsx", TestContext.Current.CancellationToken);

        Assert.Equal(first.Path, second.Path);
        Assert.False(second.IsNew);
        Assert.Single(Directory.GetFiles(_dir.Path, "*", SearchOption.AllDirectories));
    }

    private static MemoryStream Content(string text) => new(Encoding.UTF8.GetBytes(text));

    public void Dispose() => _dir.Dispose();
}
