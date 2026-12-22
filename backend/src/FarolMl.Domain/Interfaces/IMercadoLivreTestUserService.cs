namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTestUserService
{
    Task<MercadoLivreTestUserDto> CreateAsync(
        string role, CancellationToken ct = default);
}
