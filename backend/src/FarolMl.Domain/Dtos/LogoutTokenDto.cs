namespace FarolMl.Domain;

public record LogoutTokenDto(
    string Subject,
    string SessionId,
    string Username);
