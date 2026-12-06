using System.Security.Cryptography;

namespace Paraplan.Parsers.Common;

/// <summary>
/// Content-addressed file storage: each file is saved once under its SHA-256,
/// as <c>objects/ab/ab12…ef.xlsx</c> or <c>objects/ab/ab12…ef.json</c>. Saving identical content again is a no-op.
/// </summary>
public sealed class Archive(string root)
{
    private string Objects => Path.Combine(root, "objects");

    /// <summary>Streams <paramref name="content"/> to disk, hashing it on the way.</summary>
    public async Task<StoredFile> PutAsync(Stream content, string extension, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Objects);
        var temp = Path.Combine(Objects, $".{Guid.NewGuid():N}.tmp");

        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var file = File.Create(temp))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            var sha256 = Convert.ToHexStringLower(hash.GetHashAndReset());
            var path = PathOf(sha256, extension);
            if (File.Exists(path))
                return new StoredFile(sha256, path, IsNew: false);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Move(temp, path);
            return new StoredFile(sha256, path, IsNew: true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    public string PathOf(string sha256, string extension) =>
        Path.Combine(Objects, sha256[..2], sha256 + extension);
}

public sealed record StoredFile(string Sha256, string Path, bool IsNew);
