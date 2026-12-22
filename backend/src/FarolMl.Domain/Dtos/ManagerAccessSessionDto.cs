namespace FarolMl.Domain;

public record ManagerAccessSessionDto(
    Guid CompanyId,
    string Username,
    string Email);
