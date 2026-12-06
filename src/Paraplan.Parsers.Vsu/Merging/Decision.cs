using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Merging;

/// <summary>
/// A choice the merge made between files, so a person can check it: structured for programs,
/// and in words for people (<see cref="Text"/>, also <see cref="ToString"/>).
/// </summary>
/// <remarks>
/// In JSON each decision says which one it is (<c>"decision": "dayChoice"</c>), then its own fields and the same <c>text</c>.
/// Not <c>kind</c> or <c>type</c>: some decisions have fields with those names.
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "decision")]
[JsonDerivedType(typeof(ArchivedVersion), "archivedVersion")]
[JsonDerivedType(typeof(ForeignStudents), "foreignStudents")]
[JsonDerivedType(typeof(SubgroupNamedGroup), "subgroupNamedGroup")]
[JsonDerivedType(typeof(DayChoice), "dayChoice")]
[JsonDerivedType(typeof(DuplicateEntries), "duplicateEntries")]
[JsonDerivedType(typeof(Rescheduled), "rescheduled")]
[JsonDerivedType(typeof(Clash), "clash")]
[JsonDerivedType(typeof(KeptInClasses), "keptInClasses")]
[JsonDerivedType(typeof(PastSkipped), "pastSkipped")]
public abstract record Decision
{
    /// <summary>The decision in words.</summary>
    public abstract string Text { get; }

    /// <summary>The rules could not tell the files apart: a person should look.</summary>
    public virtual bool IsAmbiguous => false;

    public sealed override string ToString() => Text;

    /// <summary>Days as ranges of consecutive dates: «2026-11-30, 2026-12-02 – 2026-12-04».</summary>
    protected static string Ranges(IEnumerable<DateOnly> dates)
    {
        var ranges = new List<(DateOnly From, DateOnly To)>();
        foreach (var date in dates.Distinct().Order())
        {
            if (ranges.Count > 0 && ranges[^1].To.AddDays(1) == date)
                ranges[^1] = (ranges[^1].From, date);
            else
                ranges.Add((date, date));
        }

        return string.Join(", ", ranges.Select(r => r.From == r.To ? $"{r.From:yyyy-MM-dd}" : $"{r.From:yyyy-MM-dd} – {r.To:yyyy-MM-dd}"));
    }
}

/// <summary>A file as decisions name it: where it is and what the site calls it.</summary>
public sealed record FileRef(Uri Url, string Title);

/// <summary>A download failed, so the version from an earlier run was used.</summary>
public sealed record ArchivedVersion(FileRef File, string Error, DateTimeOffset Published) : Decision
{
    public override string Text => $"«{File.Title}» could not be downloaded ({Error}); the version of {Published:yyyy-MM-dd} is used.";
}

/// <summary>Foreign students of a group have a file of their own, so they became a group of their own.</summary>
public sealed record ForeignStudents(string Group, string Renamed, FileRef File) : Decision
{
    public override string Text => $"«{Group}» in «{File.Title}» is the group's foreign students: listed as «{Renamed}».";
}

/// <summary>A file called a group the way its subgroups begin: the group's own name is used.</summary>
/// <param name="Name">As the file writes it: «25РФ1д_2».</param>
/// <param name="Group">The group it is: «25РФ1д», with subgroups «25РФ1д_2_1», «25РФ1д_2_2».</param>
public sealed record SubgroupNamedGroup(string Name, string Group, FileRef File) : Decision
{
    public override string Text => $"«{Name}» in «{File.Title}» is the group «{Group}», named like its subgroups: listed as «{Group}».";
}

public enum DayChoiceReason
{
    /// <summary>The files say the same: nothing was really chosen.</summary>
    Identical,
    NarrowerPeriod,
    NewerVersion,
    /// <summary>The same period, published at the same time, different content.</summary>
    Ambiguous,
}

/// <summary>Several files cover these group days; the winner's classes are used.</summary>
public sealed record DayChoice(
    IReadOnlyList<string> Groups, IReadOnlyList<DateOnly> Dates, FileRef Winner, FileRef Loser, DayChoiceReason Reason) : Decision
{
    public override bool IsAmbiguous => Reason == DayChoiceReason.Ambiguous;

    public override string Text
    {
        get
        {
            var who = Groups.Count <= 3 ? string.Join(", ", Groups) : $"{Groups.Count} groups";
            var why = Reason switch
            {
                DayChoiceReason.NarrowerPeriod => "narrower period",
                DayChoiceReason.NewerVersion => "newer version",
                _ => "AMBIGUOUS: same period, published at the same time, different content",
            };

            return Reason == DayChoiceReason.Identical
                ? $"{who}, {Ranges(Dates)}: «{Winner.Title}» and «{Loser.Title}» are identical."
                : $"{who}, {Ranges(Dates)}: «{Winner.Title}» over «{Loser.Title}» ({why}).";
        }
    }
}

/// <summary>The same session entries in several files, kept once.</summary>
public sealed record DuplicateEntries(int Count) : Decision
{
    public override string Text => $"{Count} session entries appeared in several files; kept once.";
}

/// <summary>
/// A newer session schedule put an exam, credit test or consultation on other days than the class schedule:
/// the class schedule's ones were dropped.
/// </summary>
/// <param name="Type">The lesson type in the class schedule: an exam, a credit test or a consultation.</param>
public sealed record Rescheduled(
    string Group, string Subject, LessonType? Type, AssessmentKind Kind,
    IReadOnlyList<DateOnly> From, IReadOnlyList<DateOnly> To, FileRef Source) : Decision
{
    public override string Text =>
        $"{Group}: «{Subject}» ({Type}) moved from {Ranges(From)} to {Ranges(To)} " +
        $"by the newer {Kind.ToString().ToLowerInvariant()} schedule «{Source.Title}».";
}

public enum ClashWinner { Session, Class }

/// <summary>A session entry and a class of another subject at the same time; the newer file stays.</summary>
/// <param name="Ambiguous">Both files were published at the same time: the class schedule stays, but a person should look.</param>
public sealed record Clash(
    string Group, DateOnly Date, TimeOnly? Start, string SessionSubject, string ClassSubject, ClashWinner Winner, bool Ambiguous)
    : Decision
{
    public override bool IsAmbiguous => Ambiguous;

    public override string Text =>
        $"{Group} {Date:yyyy-MM-dd} {Start:HH:mm}: the session schedule says «{SessionSubject}», " +
        $"the class schedule says «{ClassSubject}»; the {(Winner == ClashWinner.Session ? "session" : "class")} schedule wins " +
        $"({(Ambiguous ? "AMBIGUOUS: published at the same time" : "newer version")}).";
}

/// <summary>Session entries that the class schedules have too, as classes: kept there.</summary>
public sealed record KeptInClasses(int Count) : Decision
{
    public override string Text => $"{Count} session entries are also in the class schedules; kept there.";
}

/// <summary>The output starts at <paramref name="Before"/>: everything earlier was dropped.</summary>
public sealed record PastSkipped(int Days, int SessionEntries, DateOnly Before) : Decision
{
    public override string Text => $"Skipped {Days} group days and {SessionEntries} session entries before {Before:yyyy-MM-dd}.";
}
