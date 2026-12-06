using System.Text.Json;

namespace Paraplan.Parsers.Vsce.Api;

/// <summary>Everything one run got from the API, read from JSON.</summary>
/// <param name="Days">The days that have a schedule, by date.</param>
/// <param name="Unpublished">The days the API has no schedule for: not published yet, Sundays, holidays.</param>
/// <param name="Problems">Responses that are not the JSON expected, or are for another date.</param>
public sealed record Snapshot(
    IReadOnlyDictionary<DateOnly, ApiDay> Days,
    IReadOnlySet<DateOnly> Unpublished,
    IReadOnlyList<string> Problems)
{
    /// <summary>camelCase names matched case-insensitively, numbers from strings too, PHP arrays as maps.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new PhpArrayConverter() },
    };

    /// <param name="responses">Response bodies by day: «2026-12-07».</param>
    public static Snapshot Read(IReadOnlyDictionary<string, string> responses)
    {
        var days = new Dictionary<DateOnly, ApiDay>();
        var unpublished = new HashSet<DateOnly>();
        var problems = new List<string>();

        foreach (var (key, body) in responses.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            if (Endpoints.DateOf(key) is not { } date)
            {
                problems.Add($"{key}: not a date.");
                continue;
            }

            switch (Classify(body))
            {
                case ApiDay day when day.Date != date:
                    problems.Add($"{key}: the response is for {Endpoints.Key(day.Date)}.");
                    break;
                case ApiDay day:
                    days[date] = day;
                    break;
                case ApiError { IsNoSchedule: true }:
                    unpublished.Add(date);
                    break;
                case ApiError error:
                    problems.Add($"{key}: the API answered «{error.Message}» (code {error.Code}).");
                    break;
                case string problem:
                    problems.Add($"{key}: {problem}");
                    break;
            }
        }

        return new Snapshot(days, unpublished, problems);
    }

    /// <summary>
    /// What a response body is: an <see cref="ApiDay"/>, an <see cref="ApiError"/>, or a string saying why it is neither.
    /// </summary>
    public static object Classify(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return $"expected a JSON object, got {root.ValueKind}.";

            if (root.TryGetProperty("areas", out _))
                return root.Deserialize<ApiDay>(Json) ?? (object)"the response is empty.";

            if (root.TryGetProperty("code", out _) && root.TryGetProperty("message", out _))
                return root.Deserialize<ApiError>(Json)!;

            return "neither a day nor an error.";
        }
        catch (JsonException e)
        {
            return $"not the JSON expected ({e.Message}).";
        }
    }
}
