using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceCorrectionResultDto(Guid Id, bool MlUpdated, string Message);
