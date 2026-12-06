namespace Paraplan.Parsers.Common.Tests;

/// <remarks>Inputs are real values from VSU files.</remarks>
public class TextTests
{
    [Theory]
    // Escaping left over in the source system.
    [InlineData("""ауд. Технопарк 2 \\\"Закон и порядок\\\\\\\" (Филиалы кафедр)""", "ауд. Технопарк 2 «Закон и порядок» (Филиалы кафедр)")]
    // Straight quotes, several in a row.
    [InlineData("""модулей "История белорусской литературы" "Современный белорусский язык", "Методический модуль" """,
        "модулей «История белорусской литературы» «Современный белорусский язык», «Методический модуль»")]
    [InlineData("""ауд. ГУ "Вит. обл. библиотека им. В.И. Ленина" (Филиалы кафедр)""", "ауд. ГУ «Вит. обл. библиотека им. В.И. Ленина» (Филиалы кафедр)")]
    // A Latin «c» in a Cyrillic word; a Latin «i»/«I» for the Belarusian «і»/«І».
    [InlineData("Великая Отечественная война cоветского народа", "Великая Отечественная война советского народа")]
    [InlineData("""ауд. УНПК "Iмкненне" (Филиалы кафедр)""", "ауд. УНПК «Імкненне» (Филиалы кафедр)")]
    // A Roman numeral typed partly in Cyrillic becomes Latin.
    [InlineData("Проектная деятельность в информационно-образовательной среде ХХI века", "Проектная деятельность в информационно-образовательной среде XXI века")]
    // English words and Roman numerals stay as they are.
    [InlineData("История белорусской литературы XI-XVII вв.", "История белорусской литературы XI-XVII вв.")]
    [InlineData("Academic building No. 2, room 111 (Chekhov street 11/44)", "Academic building No. 2, room 111 (Chekhov street 11/44)")]
    // Spacing around punctuation.
    [InlineData("Педагогика ( ПЗ )", "Педагогика (ПЗ)")]
    public void Cleans(string input, string expected)
    {
        Assert.Equal(expected, Text.Clean(input));
    }

    [Theory]
    [InlineData("Правоведение.", "Правоведение")]
    [InlineData("Образование в области физической культуры.", "Образование в области физической культуры")]
    [InlineData("Правоведение. Судебно-прокурорская деятельность", "Правоведение. Судебно-прокурорская деятельность")]
    public void Drops_trailing_period_from_labels(string input, string expected)
    {
        Assert.Equal(expected, Text.Label(input));
    }

    [Theory]
    [InlineData("ауд.306", "ауд. 306")]
    [InlineData("ауд 208", "ауд. 208")]
    [InlineData("ауд. 509a", "ауд. 509а")] // The Latin «a» becomes Cyrillic.
    [InlineData("ауд. 25а (ФСП, ФФКиС)", "ауд. 25а (ФСП, ФФКиС)")]
    [InlineData("ауд. Периодика (холл)", "ауд. Периодика (холл)")]
    [InlineData("Academic building No. 2a, room 5 (25/15 Suvorova street)", "Academic building No. 2a, room 5 (25/15 Suvorova street)")]
    public void Writes_rooms_the_same_way(string input, string expected)
    {
        Assert.Equal(expected, Text.Room(input));
    }

    [Theory]
    [InlineData("Слепцова Л. Ю.", "Слепцова Л. Ю.")]
    [InlineData("Синютич А.А.", "Синютич А. А.")]
    [InlineData("Кунттыш М.ф.", "Кунттыш М. Ф.")]
    [InlineData("Чжао Л. .", "Чжао Л.")]
    [InlineData("Ballo Yu.A.", "Ballo Yu. A.")]
    [InlineData("Зайцева И. П., Кунтыш М.Ф.", "Зайцева И. П., Кунтыш М. Ф.")]
    [InlineData("Вакансия", "Вакансия")]
    public void Writes_people_the_same_way(string input, string expected)
    {
        Assert.Equal(expected, Text.People(input));
    }
}
