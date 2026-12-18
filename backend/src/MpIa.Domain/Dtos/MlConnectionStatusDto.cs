using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record MlConnectionStatusDto(
    bool LocalIntegration,
    bool Connected,
    string Status,
    string Nickname,
    long MlUserId,
    string ConnectedBy,
    DateTime? ConnectedAt,
    DateTime? LastSyncAt,
    string LastError,
    MlImportStatusDto? LatestImport);
