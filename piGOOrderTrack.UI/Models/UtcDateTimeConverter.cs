using System.Text.Json;
using System.Text.Json.Serialization;

namespace piGOOrderTrack.UI.Models;

/// <summary>
/// All timestamps are stored as UTC but come back from EF with Kind=Unspecified,
/// which System.Text.Json would serialize without the "Z" suffix — JS would then
/// misread them as local time. This converter stamps Kind=Utc on the way out.
/// </summary>
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("O"));
}
