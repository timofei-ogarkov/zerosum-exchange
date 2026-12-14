using System.Text.Json;

namespace ZeroSum.Api.Tests;

public class DecimalJsonConverterTests
{
  [Theory]
  [InlineData("10301.500000", "10301.5")]
  [InlineData("348.250", "348.25")]
  [InlineData("5.0000", "5")]
  [InlineData("0.000000", "0")]
  [InlineData("-10000.000000", "-10000")]
  [InlineData("0.000001", "0.000001")]
  [InlineData("1000000.25", "1000000.25")]
  public void Write_DropsTrailingZerosOnly(string input, string expected)
  {
    var options = new JsonSerializerOptions();
    options.Converters.Add(new DecimalJsonConverter());

    var json = JsonSerializer.Serialize(new { value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture) }, options);

    Assert.Equal($"{{\"value\":{expected}}}", json);
  }

  [Fact]
  public void Write_NullableDecimal_UsesTheSameRule()
  {
    var options = new JsonSerializerOptions();
    options.Converters.Add(new DecimalJsonConverter());

    Assert.Equal("{\"price\":99.5,\"none\":null}", JsonSerializer.Serialize(new { price = (decimal?)99.50m, none = (decimal?)null }, options));
  }
}
