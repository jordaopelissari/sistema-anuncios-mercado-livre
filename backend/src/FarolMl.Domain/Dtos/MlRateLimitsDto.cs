using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record MlRateLimitsDto(
    double? RequestsPerSecondPerCompany,
    int? MaxConcurrentPerCompany,
    int? MaxConcurrentRequests,
    double DefaultRequestsPerSecondPerCompany,
    int DefaultMaxConcurrentPerCompany,
    int DefaultMaxConcurrentRequests);
