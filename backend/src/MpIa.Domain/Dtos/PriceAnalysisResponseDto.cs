using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PriceAnalysisResponseDto(
    IReadOnlyList<PriceAnalysisItemDto> Items,
    PriceAnalysisSummaryDto Summary);
