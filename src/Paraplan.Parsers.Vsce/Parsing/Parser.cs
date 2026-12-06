using System.Globalization;
using Paraplan.Parsers.Vsce.Api;

namespace Paraplan.Parsers.Vsce.Parsing;

/// <summary>Turns the API's days into classes by group and date.</summary>
/// <remarks>
/// A day lists, by department, the groups with classes and what each does in every academic hour, by subgroup.
/// Hours in a row with the same subject, teacher and room become one class, as on the college's site.
/// </remarks>
public static class Parser
{
    /// <param name="from">The first day of the output; null keeps the past too.</param>
    public static ParsedSchedule Parse(Snapshot snapshot, DateOnly? from = null)
    {
        var findings = new Findings();
        foreach (var problem in snapshot.Problems)
            findings.Problem(problem);

        var published = new List<PublishedDay>();
        var groups = new Dictionary<int, Group>();
        var lessons = new Dictionary<(int Group, DateOnly Date), List<Lesson>>();

        foreach (var (date, day) in snapshot.Days.Where(d => from is null || d.Key >= from).OrderBy(d => d.Key))
        {
            if (day.Bells is not { Hours.Count: > 0 } bells)
            {
                findings.Problem($"{Endpoints.Key(date)}: no bell times, so no class has a time.");
                continue;
            }

            published.Add(new PublishedDay(date, Clean(bells.Name), day.Areas.Select(a => Text.Clean(a.Area.Name)).ToList()));
            var teachers = new Teachers(day);

            foreach (var area in day.Areas)
            {
                foreach (var api in area.Groups)
                {
                    if (ToGroup(area, api) is not { } group)
                    {
                        findings.Problem($"{Endpoints.Key(date)}: group «{api.Group.Name}» has id «{api.Group.Value}», not a number.");
                        continue;
                    }

                    // The latest day's name and course count, should they change.
                    groups[group.Id] = group;
                    lessons[(group.Id, date)] = Lessons(group.Name, date, api, bells, teachers, findings);
                }
            }
        }

        // The API said so for every day: the holidays, not a fault. With no answer at all, the run has its errors.
        if (published.Count == 0 && snapshot.Unpublished.Count > 0 && findings.Problems.Count == 0)
            findings.Warning("No day has a schedule: none published yet, or the holidays.");
        else if (published.Count > 0 && groups.Count == 0)
            findings.Problem("No groups.");

        // Every group of a department gets every day the department has a schedule: a day the group is not listed
        // on, it has no classes. A department not listed has nothing published that day, so its groups get nothing.
        var ordered = groups.Values
            .OrderBy(g => g.Area, StringComparer.Ordinal)
            .ThenBy(g => g.Name, StringComparer.Ordinal)
            .ToList();
        var days = new List<GroupDay>();
        foreach (var group in ordered)
        {
            foreach (var day in published.Where(p => p.Areas.Contains(group.Area)))
                days.Add(new GroupDay(group.Name, day.Date, lessons.GetValueOrDefault((group.Id, day.Date)) ?? []));
        }

        return new ParsedSchedule(published, ordered, days, findings.Problems, findings.Warnings);
    }

    /// <summary>«0» → null, the whole group; «1» → «подгр. 1».</summary>
    public static string? Audience(int subgroup) =>
        subgroup == 0 ? null : $"подгр. {subgroup.ToString(CultureInfo.InvariantCulture)}";

    private static Group? ToGroup(ApiArea area, ApiGroup api) =>
        int.TryParse(api.Group.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? new Group(
                id,
                Text.Clean(api.Group.Name),
                Clean(api.Group.Fullname),
                Text.Clean(area.Area.Name),
                api.Course,
                api.Extramural ? StudyForm.PartTime : StudyForm.FullTime)
            : null;

    /// <summary>The group's classes that day: each subgroup's hours, those in a row with the same class as one.</summary>
    private static List<Lesson> Lessons(
        string group, DateOnly date, ApiGroup api, ApiBells bells, Teachers teachers, Findings findings)
    {
        var hours = new List<Hour>();
        var timeless = new List<int>();
        foreach (var (number, classes) in api.Hours.OrderBy(h => h.Key))
        {
            if (number < 0)
            {
                findings.Problem($"{group} {Endpoints.Key(date)}: hour {number}, before hour 0.");
                continue;
            }

            // Past the day's bells: the class is real, its time unknown. A slip in the college's bells, not the API.
            if (number >= bells.Hours.Count)
                timeless.Add(number);

            foreach (var (subgroup, item) in classes.OrderBy(c => c.Key))
            {
                var room = Teachers.Room(item.Room);
                var teacher = teachers.Of(api.Group.Name, number, classes.Count, room);
                hours.Add(new Hour(
                    number,
                    subgroup,
                    Text.Clean(item.Occupation),
                    teacher.Count > 0 ? string.Join(", ", teacher) : null,
                    item.Room is { Name: var name } && !string.IsNullOrWhiteSpace(name) ? Text.Clean(name) : null));
            }
        }

        if (timeless.Count > 0)
        {
            findings.Warning(
                $"{group} {Endpoints.Key(date)}: {(timeless.Count == 1 ? "hour" : "hours")} {string.Join(", ", timeless)} " +
                $"past the day's bells «{bells.Name}», which have {bells.Hours.Count} hours from 0: their classes have no time.");
        }

        var lessons = new List<Lesson>();
        foreach (var part in hours.GroupBy(h => h.Subgroup))
        {
            Hour? first = null, last = null;
            foreach (var hour in part.OrderBy(h => h.Number))
            {
                if (first is not null && last is not null && hour.Number == last.Number + 1 && hour.SameClass(last))
                {
                    last = hour;
                    continue;
                }

                if (first is not null)
                    lessons.Add(ToLesson(group, date, first, last!, bells));
                first = last = hour;
            }

            if (first is not null)
                lessons.Add(ToLesson(group, date, first, last!, bells));
        }

        lessons = lessons
            .OrderBy(l => l.Number)
            .ThenBy(l => l.Audience, StringComparer.Ordinal)
            .ThenBy(l => l.Subject, StringComparer.Ordinal)
            .ToList();
        Clashes(lessons, findings);
        return lessons;
    }

    private static Lesson ToLesson(string group, DateOnly date, Hour first, Hour last, ApiBells bells) =>
        new(
            group,
            date,
            first.Number,
            last.Number - first.Number + 1,
            first.Number < bells.Hours.Count ? bells.Hours[first.Number].Start : null,
            last.Number < bells.Hours.Count ? bells.Hours[last.Number].End : null,
            first.Subject,
            LessonTypes.Parse(first.Subject),
            Audience(first.Subgroup),
            first.Teacher,
            first.Room);

    /// <summary>Two classes at once for the same students: likely a slip on the site, possibly a real overlap.</summary>
    private static void Clashes(IReadOnlyList<Lesson> day, Findings findings)
    {
        for (var i = 0; i < day.Count; i++)
        {
            for (var j = i + 1; j < day.Count; j++)
            {
                var (a, b) = (day[i], day[j]);
                var overlap = a.Number <= b.LastNumber && b.Number <= a.LastNumber;
                if (overlap && (a.Audience is null || b.Audience is null || a.Audience == b.Audience))
                {
                    findings.Warning(
                        $"{a.Group} {a.Date:yyyy-MM-dd} hour {Math.Max(a.Number, b.Number)}: «{a.Subject}» ({a.Audience ?? "все"}) " +
                        $"and «{b.Subject}» ({b.Audience ?? "все"}) at the same time.");
                }
            }
        }
    }

    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Text.Clean(text);

    /// <summary>One academic hour of one subgroup.</summary>
    private sealed record Hour(int Number, int Subgroup, string Subject, string? Teacher, string? Room)
    {
        public bool SameClass(Hour other) => Subject == other.Subject && Teacher == other.Teacher && Room == other.Room;
    }

    /// <summary>Problems and warnings in the order found, each once.</summary>
    private sealed class Findings
    {
        private readonly List<string> _problems = [];
        private readonly List<string> _warnings = [];
        private readonly HashSet<string> _seenProblems = [];
        private readonly HashSet<string> _seenWarnings = [];

        public IReadOnlyList<string> Problems => _problems.ToList();
        public IReadOnlyList<string> Warnings => _warnings.ToList();

        public void Problem(string text)
        {
            if (_seenProblems.Add(text))
                _problems.Add(text);
        }

        public void Warning(string text)
        {
            if (_seenWarnings.Add(text))
                _warnings.Add(text);
        }
    }
}
