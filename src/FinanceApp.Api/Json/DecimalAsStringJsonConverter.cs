using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinanceApp.Api.Json;

/// <summary>
/// Section 6: money (and quantities) travel as decimal strings ("1250.50") so no client ever parses
/// a binary float. Accepts both strings and JSON numbers when reading, always writes strings.
/// </summary>
public sealed class DecimalAsStringJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                var text = reader.GetString();
                return decimal.TryParse(
                    text,
                    System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var parsed)
                    ? parsed
                    : throw new JsonException($"'{text}' is not a valid decimal value.");

            case JsonTokenType.Number:
                return reader.GetDecimal();

            default:
                throw new JsonException($"Unexpected token {reader.TokenType} for a decimal value.");
        }
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>Nullable decimals follow the same rule.</summary>
public sealed class NullableDecimalAsStringJsonConverter : JsonConverter<decimal?>
{
    private readonly DecimalAsStringJsonConverter _inner = new();

    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? null : _inner.Read(ref reader, typeof(decimal), options);

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        _inner.Write(writer, value.Value, options);
    }
}
