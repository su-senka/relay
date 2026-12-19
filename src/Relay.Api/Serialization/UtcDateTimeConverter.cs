using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Relay.Api.Serialization;

public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        // EF reads datetime2 back as Unspecified even though the stored value is UTC.
        // Running ToUniversalTime on it would shift the instant by the server offset.
        var utc = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();

        writer.WriteStringValue(utc.ToString(Format, CultureInfo.InvariantCulture));
    }
}
