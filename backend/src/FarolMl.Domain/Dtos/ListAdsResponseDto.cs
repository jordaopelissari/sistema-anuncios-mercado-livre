using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record ListAdsResponseDto(
    IReadOnlyList<AdResponseDto> Ads,
    Dictionary<string, long> Counts,
    long Total,
    long FilteredTotal,
    int Offset,
    long Limit);
