using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record StatusResponseDto(string Mode, IReadOnlyList<StatusStepDto> Steps);
