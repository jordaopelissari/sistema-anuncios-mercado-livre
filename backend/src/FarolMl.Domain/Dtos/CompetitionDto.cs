using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CompetitionDto(
    Guid AdId,
    string CatalogProductId,
    string Status,
    decimal? PriceToWin,
    decimal CurrentPrice,
    double VisitShare,
    int CompetitorsSharingFirstPlace,
    IReadOnlyList<string> Boosts,
    string WinnerSeller,
    decimal? WinnerPrice,
    DateTime ReadAt);
