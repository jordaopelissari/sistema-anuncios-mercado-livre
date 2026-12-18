using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record MlRateLimitsDto(
    double? RequestsPerSecondPerCompany,
    int? MaxConcurrentPerCompany,
    int? MaxConcurrentRequests,
    double DefaultRequestsPerSecondPerCompany,
    int DefaultMaxConcurrentPerCompany,
    int DefaultMaxConcurrentRequests);
