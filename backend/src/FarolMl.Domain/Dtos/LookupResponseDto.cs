using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record LookupResponseDto(bool Found, CatalogProductDto? Product);
