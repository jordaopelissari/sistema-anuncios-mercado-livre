using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record SaveManagerResponseDto(
    bool Ok,
    string Username,
    string Email,
    bool Registered,
    [property: JsonPropertyName("senha_gerada")] string GeneratedPassword,
    bool KeycloakProvisioned);
