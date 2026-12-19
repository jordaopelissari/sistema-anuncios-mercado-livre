using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceAnalysisItemDto(
    int Id,
    string Title,
    string PhotoKey,
    string MlId,
    bool Active,
    decimal Price,
    decimal MarketPrice,
    decimal BandMin,
    decimal BandMax,
    int Comparables,
    decimal DeviationPct,
    string Status,
    string MlSyncStatus,
    string MlSyncMessage);
