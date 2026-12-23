using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record SignupResponseDto(
    bool Ok,
    Guid CompanyId,
    string CompanyName,
    string Username,
    string Email,
    string Plan,
    string ConnectionMethod,
    string SecondFactor,
    bool KeycloakProvisioned,
    bool GoogleSsoAvailable,
    bool ActivationEmailSent);
