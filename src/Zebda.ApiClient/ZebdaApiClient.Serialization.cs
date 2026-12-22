using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zebda.ApiClient;

public partial class ZebdaApiClient
{
    /// <summary>
    /// NSwag puts the string-enum converter on single enum properties only, not on lists of enums (e.g.
    /// <c>AdminOrderDetails.NextStatuses</c>), while the API sends every enum as its name.
    /// </summary>
    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) =>
        settings.Converters.Add(new JsonStringEnumConverter());
}
