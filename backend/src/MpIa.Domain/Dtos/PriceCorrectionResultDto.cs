using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PriceCorrectionResultDto(int Id, bool MlUpdated, string Message);
