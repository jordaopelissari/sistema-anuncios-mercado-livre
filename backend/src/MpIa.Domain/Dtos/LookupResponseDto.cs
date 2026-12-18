using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record LookupResponseDto(bool Found, CatalogProductDto? Product);
