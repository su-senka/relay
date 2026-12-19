using System.Text.Json;
using Shouldly;
using Relay.Api.Serialization;

namespace Relay.Unit.Serialization;

public sealed class UtcDateTimeConverterTests
{
    private static JsonSerializerOptions Options()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new UtcDateTimeConverter());
        return options;
    }

    [Fact]
    public void Unspecified_IsTreatedAsUtc_NotShifted()
    {
        var value = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);

        JsonSerializer.Serialize(value, Options()).ShouldBe("\"2026-01-02T03:04:05.0000000Z\"");
    }

    [Fact]
    public void Utc_IsWrittenWithZ()
    {
        var value = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        JsonSerializer.Serialize(value, Options()).ShouldBe("\"2026-01-02T03:04:05.0000000Z\"");
    }

    [Fact]
    public void Local_IsConvertedToUtc_AndEndsWithZ()
    {
        var value = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local);

        var json = JsonSerializer.Serialize(value, Options());

        json.ShouldEndWith("Z\"");
        JsonSerializer.Deserialize<DateTime>(json, Options()).ToUniversalTime()
            .ShouldBe(value.ToUniversalTime());
    }

    [Fact]
    public void NullableDateTime_UsesConverter()
    {
        DateTime? value = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);

        JsonSerializer.Serialize(value, Options()).ShouldBe("\"2026-01-02T03:04:05.0000000Z\"");
    }
}
