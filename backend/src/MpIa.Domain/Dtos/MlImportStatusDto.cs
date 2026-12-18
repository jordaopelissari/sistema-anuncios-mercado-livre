using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record MlImportStatusDto(
    int Id,
    string Status,
    int TotalItems,
    int ImportedItems,
    string Message,
    DateTime StartedAt,
    DateTime? FinishedAt);
