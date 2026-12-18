using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceAnalysisResponseDto(
    IReadOnlyList<PriceAnalysisItemDto> Items,
    PriceAnalysisSummaryDto Summary);
