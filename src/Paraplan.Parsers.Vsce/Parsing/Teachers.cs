using Paraplan.Parsers.Vsce.Api;

namespace Paraplan.Parsers.Vsce.Parsing;

/// <summary>
/// Who teaches a class. The API lists classes under groups without teachers, and teachers with the group and room
/// of each academic hour, so the two are matched: by the group and the hour, then by the room when the group is
/// split; a section that joins several groups is listed under its own name, so its class is matched by the hour and
/// the room alone.
/// </summary>
public sealed class Teachers
{
    private readonly Dictionary<(string Group, int Hour), List<(string Teacher, string? Room)>> _byGroup = [];
    private readonly Dictionary<(int Hour, string Room), List<string>> _bySection = [];

    /// <param name="day">Every department's teachers that day: a section can take students of both.</param>
    public Teachers(ApiDay day)
    {
        var groups = day.Areas.SelectMany(a => a.Groups).Select(g => g.Group.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var lecturer in day.Areas.SelectMany(a => a.Lecturers))
        {
            var name = Text.People(lecturer.Lecturer.Name);
            foreach (var (hour, entries) in lecturer.Hours)
            {
                foreach (var entry in entries)
                {
                    var room = Room(entry.Room);
                    if (groups.Contains(entry.Group))
                    {
                        Add(_byGroup, (entry.Group, hour), (name, room));
                    }
                    else if (room is not null)
                    {
                        // A section, «Н-2-2026»: one entry per group in it, all alike.
                        Add(_bySection, (hour, room), name);
                    }
                }
            }
        }
    }

    /// <summary>The teachers of a class, in the order the API lists them; none when no entry matches.</summary>
    /// <param name="group">The group's short name, «ПА-1».</param>
    /// <param name="classes">How many classes the group has in the hour: one for the whole group, two for halves.</param>
    /// <param name="room">The class's room id, see <see cref="Room"/>.</param>
    public IReadOnlyList<string> Of(string group, int hour, int classes, string? room)
    {
        if (_byGroup.TryGetValue((group, hour), out var direct))
        {
            // The whole group: whoever has it then. Halves: whoever has it in the half's room; two in one room,
            // such as two teachers of physical education in the gym, both teach each half as far as the API tells.
            var matched = classes == 1 ? direct : direct.Where(d => d.Room == room).ToList();
            if (matched.Count > 0)
                return matched.Select(d => d.Teacher).Distinct().ToList();
        }

        return room is not null && _bySection.TryGetValue((hour, room), out var section)
            ? section.Distinct().ToList()
            : [];
    }

    /// <summary>A room by its id, so that two rooms with one name are told apart; null when there is none.</summary>
    public static string? Room(ApiItem? room) =>
        room is null || string.IsNullOrWhiteSpace(room.Value) ? null : room.Value.Trim();

    private static void Add<TKey, TValue>(Dictionary<TKey, List<TValue>> map, TKey key, TValue value) where TKey : notnull
    {
        if (!map.TryGetValue(key, out var list))
            map[key] = list = [];
        list.Add(value);
    }
}
