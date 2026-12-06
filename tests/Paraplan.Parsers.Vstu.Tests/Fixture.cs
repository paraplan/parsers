namespace Paraplan.Parsers.Vstu.Tests;

/// <summary>Real API responses, see <c>Fixtures/</c>.</summary>
internal static class Fixture
{
    /// <summary>
    /// Every saved response by its endpoint: <c>group-exam-338.json</c> is «group/exam/338».
    /// </summary>
    public static IReadOnlyDictionary<string, string> Responses() =>
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures"), "*.json")
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path).Replace('-', '/'), File.ReadAllText);
}
