using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record AnswerSuggestionDto(
    string SuggestedText,
    double Confidence,
    string Kind,
    bool HumanOnly,
    string Note);
