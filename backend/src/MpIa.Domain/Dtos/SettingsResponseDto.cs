using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record SettingsResponseDto(
    [property: JsonPropertyName("cadastro_start_field")] string RegistrationStartField,
    string Appearance,
    AdTemplateDto AdTemplate,
    decimal SalesFeePercent,
    int PhotoLimitPerAd,
    int PhotoLimitMax,
    double AiConfidenceThreshold,
    PaginationDto Pagination,
    MlRateLimitsDto? MlRateLimits);
