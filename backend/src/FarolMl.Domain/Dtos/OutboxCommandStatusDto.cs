namespace FarolMl.Domain;

public record OutboxCommandStatusDto(
    Guid Id,
    Guid CompanyId,
    string AggregateType,
    Guid AggregateId,
    string CommandType,
    string Status,
    int Attempts,
    string LastError,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime NextAttemptAt,
    DateTime? ProcessedAt);
