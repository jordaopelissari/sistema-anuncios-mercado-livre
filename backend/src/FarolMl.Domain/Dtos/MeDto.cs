using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record MeDto(
    string Username,
    string Role,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Email,
    [property: JsonPropertyName("first_name")] string FirstName);
