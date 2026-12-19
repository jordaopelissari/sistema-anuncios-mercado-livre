using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record AdTemplateDto(bool Enabled, string Html, int Version);
