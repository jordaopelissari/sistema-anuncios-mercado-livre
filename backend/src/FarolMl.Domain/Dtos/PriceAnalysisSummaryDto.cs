using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceAnalysisSummaryDto(
    int Total,
    int Wrong,
    int Above,
    int Below,
    int Ok,
    int CatalogTotal);
