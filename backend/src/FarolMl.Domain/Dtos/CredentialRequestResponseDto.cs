using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CredentialRequestResponseDto(
    int Id,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Username,
    string Kind,
    string NewUsername,
    string Status,
    DateTime CreatedAt);
