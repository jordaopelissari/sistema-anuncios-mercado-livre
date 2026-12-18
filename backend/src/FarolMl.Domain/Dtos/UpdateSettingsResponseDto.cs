using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record UpdateSettingsResponseDto(bool Ok, bool TemplateChanged, int TemplateVersion);
