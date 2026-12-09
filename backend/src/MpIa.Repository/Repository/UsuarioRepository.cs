using Dapper;
using MpIa.Domain;

namespace MpIa.Repository;

public interface IUsuarioRepository
{
    Task<IReadOnlyList<LiberacaoUsuario>> ListarLiberacoesAsync(
        string lojaId, CancellationToken ct = default);
    Task SalvarLiberacaoAsync(LiberacaoUsuario liberacao, CancellationToken ct = default);
    Task CascataSuperUsuarioAsync(string lojaId, string username, CancellationToken ct = default);
    Task<Credencial?> ObterCredencialAsync(string username, CancellationToken ct = default);
    Task SalvarCredencialAsync(Credencial credencial, CancellationToken ct = default);
    Task RenomearCredencialAsync(string usernameAntigo, string usernameNovo, CancellationToken ct = default);
    Task<IReadOnlyList<SolicitacaoCredencial>> ListarSolicitacoesAsync(CancellationToken ct = default);
    Task<int> CriarSolicitacaoAsync(SolicitacaoCredencial solicitacao, CancellationToken ct = default);
    Task ResolverSolicitacaoAsync(int id, string status, string username, CancellationToken ct = default);
}

public sealed class UsuarioRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IUsuarioRepository
{
    public async Task<IReadOnlyList<LiberacaoUsuario>> ListarLiberacoesAsync(
        string lojaId, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<LiberacaoUsuario>(
            "SELECT * FROM sp_usuarios_listar(@p_loja)", new { p_loja = lojaId }, ct);
        return rows.ToList();
    }

    public Task SalvarLiberacaoAsync(LiberacaoUsuario u, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_liberacao_salvar(@p_loja, @p_username, @p_email, @p_criar, @p_publicar, @p_alterar_preco, @p_editar_identidade, @p_editar_banner, @p_editar_margem, @p_editar_limite_fotos, @p_editar_indice_ia, @p_validar_preco, @p_ver_relatorios, @p_atualizado_em)",
            new
            {
                p_loja = u.LojaId, p_username = u.Username, p_email = u.Email,
                p_criar = u.CriarAnuncios, p_publicar = u.PublicarAnuncios,
                p_alterar_preco = u.AlterarPreco,
                p_editar_identidade = u.EditarIdentidade,
                p_editar_banner = u.EditarBanner,
                p_editar_margem = u.EditarMargem,
                p_editar_limite_fotos = u.EditarLimiteFotos,
                p_editar_indice_ia = u.EditarIndiceIa,
                p_validar_preco = u.ValidarPreco,
                p_ver_relatorios = u.VerRelatorios,
                p_atualizado_em = u.AtualizadoEm ?? DateTime.UtcNow,
            }, ct);

    public Task CascataSuperUsuarioAsync(string lojaId, string username, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_liberacao_cascata_super_usuario(@p_loja, @p_username)",
            new { p_loja = lojaId, p_username = username }, ct);

    public Task<Credencial?> ObterCredencialAsync(string username, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Credencial>(
            "SELECT * FROM sp_credencial_obter(@p_username)", new { p_username = username }, ct);

    public Task SalvarCredencialAsync(Credencial c, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_credencial_salvar(@p_username, @p_loja_id, @p_papel, @p_senha_hash, @p_atualizado_em)",
            new
            {
                p_username = c.Username, p_loja_id = c.LojaId, p_papel = c.Papel,
                p_senha_hash = c.SenhaHash, p_atualizado_em = c.AtualizadoEm,
            }, ct);

    public Task RenomearCredencialAsync(string usernameAntigo, string usernameNovo, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_credencial_renomear(@p_username_antigo, @p_username_novo)",
            new { p_username_antigo = usernameAntigo, p_username_novo = usernameNovo }, ct);

    public async Task<IReadOnlyList<SolicitacaoCredencial>> ListarSolicitacoesAsync(CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<SolicitacaoCredencial>(
            "SELECT * FROM sp_solicitacoes_listar()", null, ct);
        return rows.ToList();
    }

    public async Task<int> CriarSolicitacaoAsync(SolicitacaoCredencial s, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", 0, System.Data.DbType.Int32,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_loja", s.LojaId);
        p.Add("p_username", s.Username);
        p.Add("p_tipo", s.Tipo);
        p.Add("p_novo_username", s.NovoUsername);
        p.Add("p_status", s.Status);
        p.Add("p_criado_em", s.CriadoEm);
        await ExecuteProcedureAsync(
            "CALL sp_solicitacao_criar(@p_id, @p_loja, @p_username, @p_tipo, @p_novo_username, @p_status, @p_criado_em)",
            p, ct);
        return p.Get<int>("p_id");
    }

    public Task ResolverSolicitacaoAsync(int id, string status, string username, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_solicitacao_resolver(@p_id, @p_status, @p_username)",
            new { p_id = id, p_status = status, p_username = username }, ct);
}
