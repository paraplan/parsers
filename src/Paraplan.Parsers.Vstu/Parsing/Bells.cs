namespace Paraplan.Parsers.Vstu.Parsing;

/// <summary>When each class («пара») starts and ends.</summary>
/// <remarks>
/// The API does not give the times: the site's page has them built in, and so does the parser.
/// If the university changes them, change them here too.
/// </remarks>
public static class Bells
{
    private static readonly (TimeOnly Start, TimeOnly End)[] Times =
    [
        (new(8, 0), new(9, 35)),
        (new(9, 50), new(11, 25)),
        (new(11, 40), new(13, 15)),
        (new(14, 0), new(15, 35)),
        (new(15, 45), new(17, 20)),
        (new(17, 30), new(19, 5)),
        (new(19, 15), new(20, 50)),
    ];

    /// <summary>The time of class <paramref name="number"/>, moved by <paramref name="offsetMinutes"/>; null for an unknown number.</summary>
    public static (TimeOnly Start, TimeOnly End)? Of(int number, int offsetMinutes = 0) =>
        number >= 1 && number <= Times.Length
            ? (Times[number - 1].Start.AddMinutes(offsetMinutes), Times[number - 1].End.AddMinutes(offsetMinutes))
            : null;
}
