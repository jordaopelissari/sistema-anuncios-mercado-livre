namespace FarolMl.Domain;

public record BffTokensDto(
    string AccessToken,
    string RefreshToken,
    string IdToken,
    int ExpiresIn);
