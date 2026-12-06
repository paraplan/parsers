using System.Globalization;

namespace Paraplan.Parsers.Vsce.Api;

/// <summary>
/// The export of the college's schedule system («Schedule Control Software»): one request gives one day of every
/// department, <c>export.php?actdate=now&amp;date=2026-12-07&amp;apikey=…</c>.
/// </summary>
/// <remarks>
/// The server is reached by its IP address and has a self-signed certificate (see <see cref="Fetching.CertificatePin"/>).
/// Requests are GET only: the API refuses a key sent any other way, so the key is in the query and never goes to logs.
/// </remarks>
public static class Endpoints
{
    public static readonly Uri Base = new("https://178.124.219.74:32500/modules/scheduleeditor/export.php");

    /// <summary>The environment variable with the API key: it is a secret, never written to the repository.</summary>
    public const string ApiKeyVariable = "VSCE_API_KEY";

    /// <summary>A day by its key in the archive and the manifest: «2026-12-07».</summary>
    public static string Key(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The day a key names, or null when it is not a date.</summary>
    public static DateOnly? DateOf(string key) =>
        DateOnly.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    /// <summary>
    /// The request for <paramref name="date"/>. <c>actdate</c> is required; «now» is what the college's own
    /// Telegram bot sent, and a past date gives the same answer.
    /// </summary>
    public static Uri Day(DateOnly date, string apiKey) =>
        new($"{Base}?actdate=now&date={Key(date)}&apikey={Uri.EscapeDataString(apiKey)}");
}
