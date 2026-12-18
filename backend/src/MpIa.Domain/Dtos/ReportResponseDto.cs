using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record ReportResponseDto(IReadOnlyList<AdDto> Ads, long Total);
