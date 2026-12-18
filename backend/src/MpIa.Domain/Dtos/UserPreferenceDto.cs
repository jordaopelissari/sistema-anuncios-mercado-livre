using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record UserPreferenceDto(string Key, string Value);
