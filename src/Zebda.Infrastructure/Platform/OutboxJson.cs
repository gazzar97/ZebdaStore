using System.Text.Json;

namespace Zebda.Infrastructure.Platform;

internal static class OutboxJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
