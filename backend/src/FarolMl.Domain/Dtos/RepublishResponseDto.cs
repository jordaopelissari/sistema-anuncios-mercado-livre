using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record RepublishResponseDto(
    IReadOnlyList<RepublishItemDto> Results,
    int RepublishedCount,
    int TemplateVersion);
