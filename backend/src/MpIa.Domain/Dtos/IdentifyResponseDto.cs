using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record IdentifyResponseDto(
    [property: JsonPropertyName("titulo")] string Title,
    [property: JsonPropertyName("confianca")] double Confidence,
    [property: JsonPropertyName("precisa_segunda_opiniao")] bool NeedsSecondOpinion,
    string PartNumber,
    string Oem,
    [property: JsonPropertyName("observacao")] string Note);
