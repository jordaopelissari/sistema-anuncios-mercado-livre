using System.ComponentModel.DataAnnotations;

namespace FarolMl.Domain;

public record UserPreferenceResponseDto(
    [param: StringLength(128)] string Key,
    [param: StringLength(10000)] string Value);
