namespace FarolMl.Domain;

public record MlLinkGateDto(
    bool Linked,
    bool SyncRequired,
    bool Passed);
