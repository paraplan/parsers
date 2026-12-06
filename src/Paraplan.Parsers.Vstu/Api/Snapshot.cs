using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vstu.Api;

/// <summary>Everything one run got from the API, read from JSON.</summary>
/// <param name="Week">Null when the week was not fetched or could not be read.</param>
/// <param name="Schedules">Rules by group id, from <see cref="Endpoints.Schedule"/>.</param>
/// <param name="Sessions">Rules by group id, from <see cref="Endpoints.Session"/>.</param>
/// <param name="Problems">Responses that are missing or are not the JSON expected.</param>
public sealed partial record Snapshot(
    ApiWeek? Week,
    IReadOnlyDictionary<GroupList, IReadOnlyList<ApiGroup>> Lists,
    IReadOnlyDictionary<int, IReadOnlyList<ApiLesson>> Schedules,
    IReadOnlyDictionary<int, IReadOnlyList<ApiLesson>> Sessions,
    IReadOnlyList<string> Problems)
{
    /// <summary>camelCase field names, dates as «2026-12-27».</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="responses">Response bodies by endpoint: «week», «group/daytime», «group/338», «group/exam/338».</param>
    public static Snapshot Read(IReadOnlyDictionary<string, string> responses)
    {
        var problems = new List<string>();

        T? Parse<T>(string endpoint) where T : class
        {
            if (!responses.TryGetValue(endpoint, out var body))
                return null;

            try
            {
                var value = JsonSerializer.Deserialize<T>(body, Json);
                if (value is null)
                    problems.Add($"{endpoint}: the response is empty.");
                return value;
            }
            catch (JsonException e)
            {
                problems.Add($"{endpoint}: not the JSON expected ({e.Message}).");
                return null;
            }
        }

        var week = Parse<ApiWeek>(Endpoints.Week);
        if (week is null && !responses.ContainsKey(Endpoints.Week))
            problems.Add($"{Endpoints.Week}: missing.");

        var lists = new Dictionary<GroupList, IReadOnlyList<ApiGroup>>();
        foreach (var list in Enum.GetValues<GroupList>())
        {
            var endpoint = Endpoints.List(list);
            if (Parse<List<ApiGroup>>(endpoint) is { } groups)
                lists[list] = groups;
            else if (!responses.ContainsKey(endpoint))
                problems.Add($"{endpoint}: missing.");
        }

        var schedules = new Dictionary<int, IReadOnlyList<ApiLesson>>();
        var sessions = new Dictionary<int, IReadOnlyList<ApiLesson>>();
        foreach (var endpoint in responses.Keys.Order(StringComparer.Ordinal))
        {
            if (GroupEndpoint().Match(endpoint) is not { Success: true } match)
                continue;

            var id = int.Parse(match.Groups["id"].Value);
            var target = match.Groups["session"].Success ? sessions : schedules;
            if (Parse<List<ApiLesson>>(endpoint) is { } lessons)
                target[id] = lessons;
        }

        return new Snapshot(week, lists, schedules, sessions, problems);
    }

    // «group/338» or «group/exam/338»; group lists like «group/daytime» have no number.
    [GeneratedRegex(@"^group/(?<session>exam/)?(?<id>\d+)$")]
    private static partial Regex GroupEndpoint();
}
