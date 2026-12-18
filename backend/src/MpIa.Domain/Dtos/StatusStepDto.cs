using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record StatusStepDto(string Key, string Label, string Status, string Detail);
