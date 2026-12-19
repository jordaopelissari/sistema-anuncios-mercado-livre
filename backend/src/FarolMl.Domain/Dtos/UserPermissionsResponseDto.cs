using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record UserPermissionsResponseDto(
    IReadOnlyList<UserPermissionsDto> Users,
    int UserLimit,
    int TotalUsers);
