using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CompanyResponseDto(
    Guid Id,
    string Slug,
    string Name,
    string Tagline,
    string Theme,
    string Logo,
    string CustomLogoUrl,
    string ManagerUsername,
    string ManagerEmail,
    bool ManagerDisabled,
    bool Active,
    string InactiveReason,
    IReadOnlyList<string> Members,
    int UserCount,
    int UserLimit,
    double? MlRequestsPerSecondOverride,
    int? MlMaxConcurrentOverride,
    string Plan);
