using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zebda.Api.Http.Json;

/// <summary>
/// A date in a request body needs <c>Z</c> or a numeric offset (docs/06 §1). The built-in converter reads a date without one in the
/// time zone of the server, so the same request would mean another moment on another machine.
/// </summary>
internal sealed class OffsetDateTimeConverter : JsonConverter<DateTimeOffset>
{
    /// <summary>The length of <c>yyyy-MM-dd</c>: what follows has no <c>-</c> except in an offset.</summary>
    private const int DateLength = 10;

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // First the built-in check, so text that it refuses stays refused.
        var value = reader.GetDateTimeOffset();
        if (reader.GetString().AsSpan(DateLength).IndexOfAny('Z', '+', '-') < 0)
        {
            throw new JsonException("The date has no offset.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value);
    }
}
