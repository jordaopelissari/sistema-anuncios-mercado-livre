using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record MeDto(
    string Username,
    string Role,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Email);
