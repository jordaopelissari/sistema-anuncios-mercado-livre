using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record AdTemplateDto(bool Enabled, string Html, int Version);
