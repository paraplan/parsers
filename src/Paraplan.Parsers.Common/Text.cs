using System.Text;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Common;

/// <summary>
/// Cleans text typed by people into spreadsheets and schedule systems, so the same thing always reads the same way.
/// Every text field the parsers produce goes through here.
/// </summary>
public static partial class Text
{
    /// <summary>
    /// For any text: collapses whitespace; drops backslashes left by escaping in the source system
    /// (<c>Технопарк 2 \\\"Закон и порядок\\\"</c>); turns straight quotes into «»; replaces Latin letters
    /// that look like Cyrillic inside Cyrillic words (<c>cоветского</c>, <c>Радзiма</c>) and Cyrillic letters inside
    /// Roman numerals (<c>ХХI</c> → <c>XXI</c>);
    /// removes spaces before punctuation and after opening brackets and quotes.
    /// </summary>
    public static string Clean(string text)
    {
        var clean = text.Replace("\\", "");
        clean = Quotes(clean);
        clean = MixedWord().Replace(clean, word => FixHomoglyphs(word.Value));
        clean = clean.Squash();
        clean = SpaceBeforePunctuation().Replace(clean, "$1");
        clean = SpaceAfterOpening().Replace(clean, "$1");
        return clean;
    }

    /// <summary>
    /// A room, always written the same way: «ауд.306» and «ауд 306» → «ауд. 306»; a Latin letter after the number,
    /// typed for a Cyrillic one, → Cyrillic: «509a» → «509а».
    /// </summary>
    public static string Room(string text)
    {
        var room = RoomPrefix().Replace(Clean(text), "ауд. ");
        return room.StartsWith("ауд. ", StringComparison.Ordinal)
            ? RoomLetter().Replace(room, m => Homoglyphs[m.Value[0]].ToString())
            : room; // «Academic building No. 2a» is English: its «a» is right.
    }

    /// <summary>A name or a label without a trailing period: «Правоведение.» → «Правоведение».</summary>
    public static string Label(string text) => Clean(text).TrimEnd('.', ' ');

    /// <summary>
    /// People, comma-separated, as «Фамилия И. О.»: initials capitalized and separated by spaces,
    /// so the same person written as «Синютич А.А.» and «Синютич А. А.» becomes one.
    /// </summary>
    public static string People(string text) =>
        string.Join(", ", Clean(RepeatedPeriods().Replace(text, "."))
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Person));

    private static string Person(string name)
    {
        var match = NameWithInitials().Match(name);
        if (!match.Success)
            return name;

        var initials = Initial().Matches(match.Groups["initials"].Value)
            .Select(i => char.ToUpperInvariant(i.Value[0]) + i.Value[1..]);
        return $"{match.Groups["surname"].Value} {string.Join(" ", initials)}";
    }

    /// <summary>An opening quote after a space, a bracket or at the start; a closing one otherwise.</summary>
    private static string Quotes(string text)
    {
        if (!text.Contains('"') && !text.Contains('“') && !text.Contains('”') && !text.Contains('„'))
            return text;

        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '"' or '“' or '”' or '„')
            {
                var opening = i == 0 || char.IsWhiteSpace(text[i - 1]) || text[i - 1] is '(' or '[' or '«';
                result.Append(opening ? '«' : '»');
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    private static string FixHomoglyphs(string word)
    {
        // A Roman numeral typed partly in Cyrillic: «ХХI» → «XXI».
        if (word.All(c => RomanNumerals.Contains(c)))
            return new string(word.Select(c => CyrillicToLatin.GetValueOrDefault(c, c)).ToArray());

        var chars = word.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (Homoglyphs.TryGetValue(chars[i], out var cyrillic))
                chars[i] = cyrillic;
        }

        return new string(chars);
    }

    private const string RomanNumerals = "IVXLCMІХСМ";

    private static readonly Dictionary<char, char> CyrillicToLatin = new()
    {
        ['І'] = 'I', ['Х'] = 'X', ['С'] = 'C', ['М'] = 'M',
    };

    /// <summary>Latin letters that look like Cyrillic ones; «i» is the Belarusian «і».</summary>
    private static readonly Dictionary<char, char> Homoglyphs = new()
    {
        ['a'] = 'а', ['c'] = 'с', ['e'] = 'е', ['i'] = 'і', ['o'] = 'о', ['p'] = 'р', ['x'] = 'х', ['y'] = 'у',
        ['A'] = 'А', ['B'] = 'В', ['C'] = 'С', ['E'] = 'Е', ['H'] = 'Н', ['I'] = 'І', ['K'] = 'К',
        ['M'] = 'М', ['O'] = 'О', ['P'] = 'Р', ['T'] = 'Т', ['X'] = 'Х',
    };

    // A word with both Cyrillic and Latin letters.
    [GeneratedRegex(@"\b(?=\w*[а-яёА-ЯЁіІўЎ])(?=\w*[a-zA-Z])\w+\b")]
    private static partial Regex MixedWord();

    [GeneratedRegex(@"^ауд\.?\s*(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex RoomPrefix();

    // «509a», «427b»… only the look-alikes: a letter right after a room number.
    [GeneratedRegex(@"(?<=\d)[aceopx](?![\p{L}\d])")]
    private static partial Regex RoomLetter();

    [GeneratedRegex(@"\s+([,.;:!?)»])")]
    private static partial Regex SpaceBeforePunctuation();

    [GeneratedRegex(@"([(«])\s+")]
    private static partial Regex SpaceAfterOpening();

    [GeneratedRegex(@"\.(?:\s*\.)+")]
    private static partial Regex RepeatedPeriods();

    // «Кацнельсон Е. И.», «Синютич А.А.», «Ballo Yu.A.»
    [GeneratedRegex(@"^(?<surname>.*?\S)\s+(?<initials>(?:\p{L}{1,2}\.\s*)+)$")]
    private static partial Regex NameWithInitials();

    [GeneratedRegex(@"\p{L}{1,2}\.")]
    private static partial Regex Initial();
}
