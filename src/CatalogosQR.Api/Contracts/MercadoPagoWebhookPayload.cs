using System.Text.Json;
using System.Text.Json.Serialization;

namespace CatalogosQR.Api.Contracts;

public sealed record MercadoPagoWebhookPayload(
    [property: JsonConverter(typeof(StringOrNumberJsonConverter))] string? Id,
    string? Type,
    string? Action,
    MercadoPagoWebhookData? Data = null,
    [property: JsonConverter(typeof(StringOrNumberJsonConverter))] string? DataId = null);

public sealed record MercadoPagoWebhookData(
    [property: JsonConverter(typeof(StringOrNumberJsonConverter))] string? Id);

public sealed class StringOrNumberJsonConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out var value)
                ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : reader.GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture),
            JsonTokenType.Null => null,
            _ => throw new JsonException("Se esperaba un identificador de texto o numérico.")
        };
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
