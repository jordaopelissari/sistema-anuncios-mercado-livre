namespace FarolMl.Domain;

public record SessionStatusDto(
    bool Authenticated,
    MeDto? User,
    string RiskLevel,
    bool StepUpRequired);
