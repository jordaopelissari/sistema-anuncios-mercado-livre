using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record MlImportStatusDto(
    Guid Id,
    string Kind,
    string Status,
    int TotalItems,
    int ImportedItems,
    string Message,
    DateTime StartedAt,
    DateTime? FinishedAt);
