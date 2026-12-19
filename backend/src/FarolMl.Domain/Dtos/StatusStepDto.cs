using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record StatusStepDto(string Key, string Label, string Status, string Detail);
