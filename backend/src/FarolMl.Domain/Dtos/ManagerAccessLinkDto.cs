namespace FarolMl.Domain;

public record ManagerAccessLinkDto(
    bool Ok,
    string Username,
    string LinkToken,
    DateTimeOffset ExpiresAt);
