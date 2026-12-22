using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record ResetManagerPasswordResponseDto(
    bool Ok,
    string Username,
    [property: JsonPropertyName("senha_gerada")] string GeneratedPassword,
    bool KeycloakProvisioned);
