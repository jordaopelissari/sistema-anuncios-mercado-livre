using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CreateCompanyResponseDto(
    bool Ok,
    Guid CompanyId,
    string CompanyName,
    string Username,
    string Email,
    string Plan,
    [property: JsonPropertyName("senha_gerada")] string GeneratedPassword,
    bool KeycloakProvisioned);
