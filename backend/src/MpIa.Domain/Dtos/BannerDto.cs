using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record BannerDto(
    [property: JsonPropertyName("store_id")] string CompanyId,
    [property: JsonPropertyName("store_name")] string CompanyName,
    string Tagline,
    string Theme,
    string Logo,
    string CustomLogoUrl);
