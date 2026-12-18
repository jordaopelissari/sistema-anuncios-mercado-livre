using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record StatusResponseDto(string Mode, IReadOnlyList<StatusStepDto> Steps);
