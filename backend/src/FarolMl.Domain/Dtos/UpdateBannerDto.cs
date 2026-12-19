using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UpdateBannerDto
{
    [JsonPropertyName("store_name")]
    [StringLength(200)]
    public string CompanyName { get; set; } = "";
    [StringLength(300)]
    public string Tagline { get; set; } = "";
    [StringLength(32)]
    public string Theme { get; set; } = "";
    [StringLength(128)]
    public string Logo { get; set; } = "";
}
