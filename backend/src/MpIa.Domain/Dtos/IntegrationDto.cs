using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record IntegrationDto(
    string ApiBaseUrl,
    string KeycloakUrl,
    bool RedisEnabled,
    string Mode);
