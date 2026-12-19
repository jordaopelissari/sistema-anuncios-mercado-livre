using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record LegacyLoginResponseDto(bool Ok, string Username, string Role, string Token);
