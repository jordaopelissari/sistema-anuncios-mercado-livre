using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record IntegrationDto(
    string ApiBaseUrl,
    string KeycloakUrl,
    bool RedisEnabled,
    string Mode);
