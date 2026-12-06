using Paraplan.Parsers.Vstu.Api;

namespace Paraplan.Parsers.Vstu.Parsing;

/// <summary>Turns the API's weekly rules into classes on dates.</summary>
/// <remarks>
/// A rule says «on Thursdays of the 1st and 3rd weeks, class 4, from 3 September to 27 December».
/// Its dates are the days in that range that fall on its day of the week in a week of the cycle it names
/// (<see cref="WeekCycle"/>). Several rules for one class, one per teacher or room, become one class.
/// </remarks>
public static class Parser
{
    /// <summary>The cycle counts as miscounted when more than one in this many one-day rules miss their week.</summary>
    private const int MissesForMiscount = 10;

    /// <param name="from">The first day of the output; null keeps the past too.</param>
    public static ParsedSchedule Parse(Snapshot snapshot, DateOnly? from = null)
    {
        var findings = new Findings();
        foreach (var problem in snapshot.Problems)
            findings.Problem(problem);

        var week = snapshot.Week is { } current ? WeekCycle.From(current) : null;
        if (week is null)
        {
            findings.Problem(snapshot.Week is null
                ? "No current week, so no dates can be worked out."
                : $"{Endpoints.Week}: week number «{snapshot.Week.NumberOfWeek}» is not 1 to {WeekCycle.Length}.");
            return new ParsedSchedule(null, [], [], findings.Problems, findings.Warnings);
        }

        var groups = new List<Group>();
        var days = new List<GroupDay>();
        var seen = new HashSet<int>();
        var rulesInAll = 0;

        foreach (var (list, listed) in snapshot.Lists.OrderBy(l => l.Key))
        {
            foreach (var api in listed.OrderBy(g => g.Name, StringComparer.Ordinal))
            {
                if (!seen.Add(api.Id))
                {
                    findings.Warning($"{api.Name}: listed more than once; the first list counts.");
                    continue;
                }

                if (!snapshot.Schedules.TryGetValue(api.Id, out var schedule))
                {
                    findings.Problem($"{api.Name}: no schedule.");
                    continue;
                }

                var rules = Rules(api, schedule, snapshot.Sessions.GetValueOrDefault(api.Id) ?? Array.Empty<ApiLesson>(), findings);
                rulesInAll += rules.Count;
                groups.Add(ToGroup(list, api));
                days.AddRange(Days(api.Name, rules, week, from, findings));
            }
        }

        if (groups.Count == 0)
            findings.Problem("No groups.");
        else if (rulesInAll == 0)
            findings.Problem("No group has any classes.");

        // A one-day rule outside the weeks it names is a slip on the site; many of them mean the cycle is miscounted.
        if (findings.OneDayRules > 0 && findings.OneDayMisses * MissesForMiscount > findings.OneDayRules)
        {
            findings.Problem(
                $"{findings.OneDayMisses} of {findings.OneDayRules} one-day rules fall in a week their week type excludes: " +
                "the week cycle is likely miscounted.");
        }

        return new ParsedSchedule(week, groups, days, findings.Problems, findings.Warnings);
    }

    /// <summary>
    /// The days a rule falls on: its day of the week, in weeks of the cycle it names, between its start and end.
    /// </summary>
    public static IEnumerable<DateOnly> DatesOf(ApiLesson rule, WeekCycle week)
    {
        var date = rule.StartDate.AddDays((rule.LessonDay - WeekCycle.DayIndex(rule.StartDate) + 7) % 7);
        for (; date <= rule.EndDate; date = date.AddDays(7))
        {
            if (WeekCycle.Matches(rule.WeekType, week.NumberOf(date)) == true)
                yield return date;
        }
    }

    /// <summary>«Все» → null, the whole group; «1» → «подгр. 1»; «Швейники» stays as it is.</summary>
    public static string? Audience(string subGroup)
    {
        var text = Text.Clean(subGroup);
        if (text.Length == 0 || text.Equals("Все", StringComparison.OrdinalIgnoreCase))
            return null;

        return text.All(char.IsDigit) ? $"подгр. {text}" : text;
    }

    /// <summary>
    /// The group's rules from its schedule and its session, each once. Part-time groups get the same rules from
    /// both, full-time groups get their exams from the session only.
    /// </summary>
    private static List<ApiLesson> Rules(ApiGroup group, IReadOnlyList<ApiLesson> schedule, IReadOnlyList<ApiLesson> session, Findings findings)
    {
        var unique = new Dictionary<long, ApiLesson>();
        foreach (var rule in schedule.Concat(session))
        {
            if (unique.TryGetValue(rule.Id, out var known))
            {
                if (!known.Equals(rule))
                    findings.Warning($"{group.Name}: rule {rule.Id} differs between the schedule and the session; the schedule's is used.");
                continue;
            }

            unique[rule.Id] = rule;
        }

        var rules = new List<ApiLesson>();
        foreach (var rule in unique.Values)
        {
            if (rule.Status is { } status && !status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                findings.Warning($"{group.Name}: rule {rule.Id} is «{status}» and is left out.");
                continue;
            }

            if (rule.Group is { } owner && owner.Id != group.Id)
            {
                findings.Problem($"{group.Name}: rule {rule.Id} belongs to {owner.Name} ({owner.Id}).");
                continue;
            }

            // Values the parser does not know mean the API has changed: the parser needs an update.
            if (Unknown(rule) is { } unknown)
            {
                findings.Problem($"{group.Name}: rule {rule.Id} ({Describe(rule)}): {unknown}.");
                continue;
            }

            // A slip in one rule is the site's to fix; the rest of the schedule is still right.
            if (rule.EndDate < rule.StartDate)
            {
                findings.Warning(
                    $"{group.Name}: rule {rule.Id} ({Describe(rule)}) ends on {rule.EndDate:yyyy-MM-dd}, " +
                    $"before it starts on {rule.StartDate:yyyy-MM-dd}, and is left out.");
                continue;
            }

            rules.Add(rule);
        }

        return rules;
    }

    /// <summary>What in the rule the parser does not know, or null.</summary>
    private static string? Unknown(ApiLesson rule) =>
        rule.LessonDay is < 0 or > 6 ? $"unknown day {rule.LessonDay}"
        : WeekCycle.Matches(rule.WeekType, 1) is null ? $"unknown week type «{rule.WeekType}»"
        : Bells.Of(rule.LessonNumber, rule.TimeOffset) is null ? $"unknown class number {rule.LessonNumber}"
        : null;

    private static Group ToGroup(GroupList list, ApiGroup api)
    {
        var form = api.FacultyType?.ToUpperInvariant() switch
        {
            "DAYTIME" => StudyForm.FullTime,
            "CORRESPONDENCE" => StudyForm.PartTime,
            _ => list switch
            {
                GroupList.Daytime => StudyForm.FullTime,
                GroupList.Correspondence => StudyForm.PartTime,
                _ => StudyForm.Unknown,
            },
        };

        return new Group(
            api.Id,
            Text.Clean(api.Name),
            list,
            form,
            Clean(api.FacultyName),
            api.CurrentCourse,
            Clean(api.Spec?.Name),
            Clean(api.EducationLevel));
    }

    /// <summary>
    /// The group's classes by date, from its first rule to its last; days without classes are there too, empty.
    /// </summary>
    private static List<GroupDay> Days(string group, IReadOnlyList<ApiLesson> rules, WeekCycle week, DateOnly? from, Findings findings)
    {
        if (rules.Count == 0)
        {
            findings.Warning($"{group}: no classes published.");
            return [];
        }

        var occurrences = new List<(ApiLesson Rule, DateOnly Date)>();
        foreach (var rule in rules)
        {
            var dates = DatesOf(rule, week).ToList();

            // Part-time rules last one day and name their week too: they check how the cycle is counted.
            if (rule.StartDate == rule.EndDate && WeekCycle.DayIndex(rule.StartDate) == rule.LessonDay)
                findings.OneDay(missed: dates.Count == 0);

            if (dates.Count == 0)
            {
                findings.Warning(
                    $"{group}: rule {rule.Id} ({Describe(rule)}) falls on no date " +
                    $"from {rule.StartDate:yyyy-MM-dd} to {rule.EndDate:yyyy-MM-dd} and is left out.");
            }

            occurrences.AddRange(dates.Select(date => (rule, date)));
        }

        var first = rules.Min(r => r.StartDate);
        var last = rules.Max(r => r.EndDate);
        if (from is { } start && start > first)
            first = start;

        var lessons = occurrences
            .Where(o => o.Date >= first && o.Date <= last)
            .GroupBy(o => new Slot(
                o.Date, o.Rule.LessonNumber, o.Rule.TimeOffset, Text.Clean(o.Rule.DisciplineName), o.Rule.TypeClassName, o.Rule.SubGroup))
            .Select(slot => ToLesson(group, slot.Key.Date, slot.Select(o => o.Rule).OrderBy(r => r.Id).ToList(), findings))
            .ToLookup(l => l.Date);

        var days = new List<GroupDay>();
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            var day = lessons[date]
                .OrderBy(l => l.Start)
                .ThenBy(l => l.Audience, StringComparer.Ordinal)
                .ThenBy(l => l.Subject, StringComparer.Ordinal)
                .ToList();
            Clashes(day, findings);
            days.Add(new GroupDay(group, date, day));
        }

        return days;
    }

    /// <summary>One class from the rules for it: one rule per teacher or room.</summary>
    private static Lesson ToLesson(string group, DateOnly date, IReadOnlyList<ApiLesson> rules, Findings findings)
    {
        var rule = rules[0];
        var (start, end) = Bells.Of(rule.LessonNumber, rule.TimeOffset)!.Value; // Checked by Invalid.

        var type = LessonTypes.Parse(rule.TypeClassName);
        if (type is null)
            findings.Problem($"Unknown class type «{rule.TypeClassName}» («{rule.ShortTypeClassName}»): add it to {nameof(LessonTypes)}.");

        return new Lesson(
            group,
            date,
            rule.LessonNumber,
            start,
            end,
            Text.Clean(rule.DisciplineName),
            type,
            Audience(rule.SubGroup),
            Join(rules.Select(r => string.IsNullOrWhiteSpace(r.Teacher?.FullName) ? null : Text.People(r.Teacher.FullName))),
            Join(rules.Select(r => string.IsNullOrWhiteSpace(r.Location) ? null : Text.Clean(r.Location))),
            rules.Select(r => r.Id).ToList());
    }

    /// <summary>Two classes at once for the same students: likely a mistake on the site, possibly a real overlap.</summary>
    private static void Clashes(IReadOnlyList<Lesson> day, Findings findings)
    {
        for (var i = 0; i < day.Count; i++)
        {
            for (var j = i + 1; j < day.Count; j++)
            {
                var (a, b) = (day[i], day[j]);
                if (a.Number == b.Number && (a.Audience is null || b.Audience is null || a.Audience == b.Audience))
                {
                    findings.Warning(
                        $"{a.Group} {a.Date:yyyy-MM-dd} #{a.Number}: «{a.Subject}» ({a.Audience ?? "все"}) " +
                        $"and «{b.Subject}» ({b.Audience ?? "все"}) at the same time.");
                }
            }
        }
    }

    private static string? Join(IEnumerable<string?> values)
    {
        var distinct = values.OfType<string>().Distinct().ToList();
        return distinct.Count > 0 ? string.Join(", ", distinct) : null;
    }

    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Text.Clean(text);

    private static readonly string[] DayNames = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];

    /// <summary>«чт #4 «Основы автоматизации конструирования», Числитель».</summary>
    private static string Describe(ApiLesson rule) =>
        $"{(rule.LessonDay is >= 0 and <= 6 ? DayNames[rule.LessonDay] : $"day {rule.LessonDay}")} #{rule.LessonNumber} " +
        $"«{rule.DisciplineName}», {rule.WeekType}";

    /// <summary>What makes rules one class: the same date, time, subject, type and part of the group.</summary>
    /// <remarks>
    /// The subject by name, not by id, as the site's own page does: a group split into language sections has
    /// «Иностранный язык» under two or three discipline ids at once, each with its own teacher and room.
    /// </remarks>
    private readonly record struct Slot(
        DateOnly Date, int Number, int Offset, string Discipline, string Type, string SubGroup);

    /// <summary>Problems and warnings in the order found, each once.</summary>
    private sealed class Findings
    {
        private readonly List<string> _problems = [];
        private readonly List<string> _warnings = [];
        private readonly HashSet<string> _seenProblems = [];
        private readonly HashSet<string> _seenWarnings = [];

        public IReadOnlyList<string> Problems => _problems.ToList();
        public IReadOnlyList<string> Warnings => _warnings.ToList();

        /// <summary>One-day rules on their day of the week, which check the week cycle.</summary>
        public int OneDayRules { get; private set; }

        /// <summary>Those of <see cref="OneDayRules"/> that fall in a week their week type excludes.</summary>
        public int OneDayMisses { get; private set; }

        public void OneDay(bool missed)
        {
            OneDayRules++;
            if (missed)
                OneDayMisses++;
        }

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
