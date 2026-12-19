using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record BannerDto(
    [property: JsonPropertyName("store_id")] Guid CompanyId,
    [property: JsonPropertyName("store_name")] string CompanyName,
    string Tagline,
    string Theme,
    string Logo,
    string CustomLogoUrl);
