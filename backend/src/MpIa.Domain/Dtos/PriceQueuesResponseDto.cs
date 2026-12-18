using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PriceQueuesResponseDto(
    IReadOnlyList<PriceQueueItemDto> CatalogQueue,
    IReadOnlyList<PriceQueueItemDto> ReviewQueue,
    bool LocalIntegration);
