using MpIa.Domain;

namespace MpIa.Repository;

public interface ILojaRepository
{
    Task<IReadOnlyList<Loja>> ListarAsync(CancellationToken ct = default);
    Task<Loja?> ObterAsync(string id, CancellationToken ct = default);
    Task AtualizarAsync(Loja loja, CancellationToken ct = default);
    Task ApagarLiberacoesAsync(string lojaId, CancellationToken ct = default);
}

public sealed class LojaRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ILojaRepository
{
    public async Task<IReadOnlyList<Loja>> ListarAsync(CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<Loja>("SELECT * FROM sp_lojas_listar()", null, ct);
        return rows.ToList();
    }

    public Task<Loja?> ObterAsync(string id, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Loja>(
            "SELECT * FROM sp_loja_obter(@p_id)", new { p_id = id }, ct);

    public Task AtualizarAsync(Loja l, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_loja_atualizar(@p_id, @p_nome, @p_tagline, @p_tema, @p_logo, @p_logo_key, @p_super_username, @p_super_email, @p_super_desativado, @p_ativa, @p_motivo_inativa, @p_limite_fotos, @p_limite_max, @p_indice_ia, @p_atualizado_em)",
            new
            {
                p_id = l.Id, p_nome = l.Nome, p_tagline = l.Tagline,
                p_tema = l.Tema, p_logo = l.Logo,
                p_logo_key = l.LogoPersonalizadoKey,
                p_super_username = l.SuperUsuarioUsername,
                p_super_email = l.SuperUsuarioEmail,
                p_super_desativado = l.SuperUsuarioDesativado,
                p_ativa = l.Ativa, p_motivo_inativa = l.MotivoInativa,
                p_limite_fotos = l.LimiteFotosPorAnuncio,
                p_limite_max = l.LimiteMaximoFotos,
                p_indice_ia = l.IndiceConfiancaIa,
                p_atualizado_em = l.AtualizadoEm,
            }, ct);

    public Task ApagarLiberacoesAsync(string lojaId, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_loja_apagar_liberacoes(@p_loja)", new { p_loja = lojaId }, ct);
}
