using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceQueuesResponseDto(
    IReadOnlyList<PriceQueueItemDto> CatalogQueue,
    IReadOnlyList<PriceQueueItemDto> ReviewQueue,
    bool LocalIntegration);
