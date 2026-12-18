using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PriceAnalysisSummaryDto(
    int Total,
    int Wrong,
    int Above,
    int Below,
    int Ok,
    int CatalogTotal);
