using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UpdateBannerDto
{
    [JsonPropertyName("store_name")]
    public string CompanyName { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "";
    public string Logo { get; set; } = "";
}
