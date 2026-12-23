using System.Text.Json.Serialization;

namespace FarolMl.Domain;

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
    MlImportStatusDto? LatestImport,
    MlImportStatusDto? LatestSync,
    bool LinkGatePassed = false,
    bool SyncRequired = false,
    bool CanManageConnection = false);
