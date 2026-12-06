using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paraplan.Parsers.Vsce.Api;

/// <summary>
/// Reads a map keyed by number the way PHP writes it: an object, <c>{"1": …, "2": …}</c>, or an array,
/// <c>[…, …]</c>, when its keys happen to be 0, 1, 2…, so that a group with a class in hour 0 has its hours as an array.
/// Both become a <see cref="Dictionary{TKey,TValue}"/> keyed by number.
/// </summary>
public sealed class PhpArrayConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType &&
        typeToConvert.GetGenericTypeDefinition() == typeof(Dictionary<,>) &&
        typeToConvert.GetGenericArguments()[0] == typeof(int);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert.GetGenericArguments()[1]))!;

    private sealed class Converter<T> : JsonConverter<Dictionary<int, T>>
    {
        public override Dictionary<int, T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var map = new Dictionary<int, T>();
            switch (reader.TokenType)
            {
                case JsonTokenType.StartArray:
                    for (var index = 0; reader.Read() && reader.TokenType != JsonTokenType.EndArray; index++)
                        map[index] = JsonSerializer.Deserialize<T>(ref reader, options)!;
                    return map;

                case JsonTokenType.StartObject:
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                    {
                        var name = reader.GetString()!;
                        if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var key))
                            throw new JsonException($"«{name}» is not a number.");

                        reader.Read();
                        map[key] = JsonSerializer.Deserialize<T>(ref reader, options)!;
                    }

                    return map;

                default:
                    throw new JsonException($"Expected an object or an array, got {reader.TokenType}.");
            }
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<int, T> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (key, item) in value)
            {
                writer.WritePropertyName(key.ToString(CultureInfo.InvariantCulture));
                JsonSerializer.Serialize(writer, item, options);
            }

            writer.WriteEndObject();
        }
    }
}
