using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZeroSum.Api;

public class DecimalJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.GetDecimal();
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(WithoutTrailingZeros(value));
    }

    public static decimal WithoutTrailingZeros(decimal value)
    {
        return value / 1.000000000000000000000000000000000m;
    }
}
