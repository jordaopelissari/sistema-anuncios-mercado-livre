using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record UpdateSettingsResponseDto(bool Ok, bool TemplateChanged, int TemplateVersion);
