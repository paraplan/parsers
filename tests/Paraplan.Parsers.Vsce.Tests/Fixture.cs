namespace Paraplan.Parsers.Vsce.Tests;

/// <summary>Real API responses, see <c>Fixtures/</c>.</summary>
internal static class Fixture
{
    /// <summary>Every saved response by its day: <c>2026-12-07.json</c> is «2026-12-07».</summary>
    public static IReadOnlyDictionary<string, string> Responses() =>
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures"), "*.json")
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), File.ReadAllText);
}
