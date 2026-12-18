using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PriceCorrectionResultDto(int Id, bool MlUpdated, string Message);
