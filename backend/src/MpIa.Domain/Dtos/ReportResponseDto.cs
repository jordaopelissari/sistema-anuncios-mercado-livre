using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record ReportResponseDto(IReadOnlyList<AdResponseDto> Ads, long Total);
