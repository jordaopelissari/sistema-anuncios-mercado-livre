using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record LegacyLoginResponseDto(bool Ok, string Username, string Role, string Token);
