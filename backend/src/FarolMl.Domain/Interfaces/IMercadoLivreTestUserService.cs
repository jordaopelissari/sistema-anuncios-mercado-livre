namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTestUserService
{
    Task<MercadoLivreTestUserDto> CreateAsync(
        string role, CancellationToken ct = default);

    Task<AddMercadoLivreTestUserBalanceDto> AddBalanceAsync(
        AddMercadoLivreTestUserBalanceDto input,
        CancellationToken ct = default);
}
