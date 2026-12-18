using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record CredentialRequestDto(
    int Id,
    [property: JsonPropertyName("store_id")] string CompanyId,
    string Username,
    string Kind,
    string NewUsername,
    string Status,
    DateTime CreatedAt);
