using System.Text.Json;

namespace Paraplan.Parsers.Common.Tests;

public sealed class ReportJsonTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    [Fact]
    public void Writes_the_shape_every_parser_shares()
    {
        var json = JsonSerializer.Serialize(
            new { Date = new DateOnly(2026, 12, 3), Start = new TimeOnly(9, 25, 30), Type = LessonType.Lecture, Room = (string?)null, Subject = "Право" },
            ReportJson.Options);

        Assert.Contains("\"date\": \"2026-12-03\"", json);
        Assert.Contains("\"start\": \"09:25\"", json);
        Assert.Contains("\"type\": \"Lecture\"", json);
        Assert.Contains("\"subject\": \"Право\"", json);
        Assert.DoesNotContain("room", json);
    }

    [Fact]
    public void Reads_times_back()
    {
        Assert.Equal(new TimeOnly(9, 25), JsonSerializer.Deserialize<TimeOnly>("\"09:25\"", ReportJson.Options));
    }

    [Fact]
    public void Creates_the_folder_of_the_output()
    {
        var output = new FileInfo(Path.Combine(_dir.Path, "out", "parsed.json"));

        ReportJson.Write(output, "{}");

        Assert.Equal("{}", File.ReadAllText(output.FullName));
    }

    public void Dispose() => _dir.Dispose();
}
