using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record RepublishResponseDto(
    IReadOnlyList<RepublishItemDto> Results,
    int RepublishedCount,
    int TemplateVersion);
