namespace FarolMl.Domain;

public record IdentificationResult(
    string Title, double Confidence, bool NeedsSecondOpinion,
    string PartNumber, string Oem, string Note);
