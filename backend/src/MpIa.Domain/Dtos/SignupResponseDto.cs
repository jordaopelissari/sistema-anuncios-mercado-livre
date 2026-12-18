using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record SignupResponseDto(
    bool Ok,
    string CompanyId,
    string CompanyName,
    string Username,
    string Email,
    string Plan,
    string ConnectionMethod,
    string SecondFactor,
    bool KeycloakProvisioned,
    bool GoogleSsoAvailable);
