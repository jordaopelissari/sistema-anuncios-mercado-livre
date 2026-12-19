using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CredentialRequestResponseDto(
    Guid Id,
    [property: JsonPropertyName("store_id")] Guid CompanyId,
    string Username,
    string Kind,
    string NewUsername,
    string Status,
    DateTime CreatedAt);
