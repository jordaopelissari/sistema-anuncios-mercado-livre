namespace FarolMl.Domain;

public record MercadoLivreTestUserDto(
    string Role,
    long Id,
    string Nickname,
    string Email,
    string Password);

public record AddMercadoLivreTestUserBalanceDto(
    string UserId,
    decimal Amount);
