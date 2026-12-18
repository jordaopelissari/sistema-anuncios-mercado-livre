using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record AnswerSuggestionDto(
    string SuggestedText,
    double Confidence,
    string Kind,
    bool HumanOnly,
    string Note);
