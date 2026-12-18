using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record ReportResponseDto(IReadOnlyList<AdResponseDto> Ads, long Total);
