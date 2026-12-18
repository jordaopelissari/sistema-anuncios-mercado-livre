using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record UserPermissionsResponseDto(
    IReadOnlyList<UserPermissionsDto> Users,
    int UserLimit,
    int TotalUsers);
