using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceCorrectionDto(Guid Id, decimal Price);
