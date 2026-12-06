using System.Text.Json;
using Paraplan.Parsers.Vsce.Api;

namespace Paraplan.Parsers.Vsce.Tests.Parsing;

/// <summary>How the API's JSON reads: PHP arrays and numbers written as strings.</summary>
public class ModelsTests
{
    [Fact]
    public void Hours_read_from_an_object()
    {
        var group = Read("""{"group":{"value":"43","name":"ПА-1"},"hours":{"3":{"1":{"occupation":"Физика"},"2":{"occupation":"Химия"}}}}""");

        Assert.Equal([3], group.Hours.Keys);
        Assert.Equal("Химия", group.Hours[3][2].Occupation);
    }

    [Fact]
    public void Hours_read_from_an_array_by_position()
    {
        // PHP writes a map whose keys run 0, 1, 2… as an array: hours from 0, the whole group as subgroup 0.
        var group = Read("""{"group":{"value":"95","name":"ЭР-152"},"hours":[[{"occupation":"Математика"}],[{"occupation":"Физкультура"}]]}""");

        Assert.Equal([0, 1], group.Hours.Keys.Order());
        Assert.Equal("Физкультура", group.Hours[1][0].Occupation);
    }

    [Fact]
    public void Numbers_read_from_strings_and_numbers_alike()
    {
        var group = Read("""{"group":{"value":"43","name":"ПА-1"},"course":"4","hours":{"1":[{"occupation":"Физика","subgroups":"2"}],"2":[{"occupation":"Физика","subgroups":1}]}}""");

        Assert.Equal(4, group.Course);
        Assert.Equal(2, group.Hours[1][0].Subgroups);
        Assert.Equal(1, group.Hours[2][0].Subgroups);
    }

    [Fact]
    public void A_key_that_is_not_a_number_is_not_the_json_expected() =>
        Assert.Throws<JsonException>(() => Read("""{"group":{"value":"43","name":"ПА-1"},"hours":{"first":[]}}"""));

    private static ApiGroup Read(string json) => JsonSerializer.Deserialize<ApiGroup>(json, Snapshot.Json)!;
}
