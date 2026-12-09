using MpIa.Domain;

namespace MpIa.Repository;

public interface IConfiguracaoRepository
{
    Task<Configuracao?> ObterAsync(CancellationToken ct = default);
    Task GarantirAsync(CancellationToken ct = default);
    Task AtualizarAsync(Configuracao configuracao, CancellationToken ct = default);
}

public sealed class ConfiguracaoRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IConfiguracaoRepository
{
    public Task<Configuracao?> ObterAsync(CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Configuracao>(
            "SELECT * FROM sp_configuracao_obter()", null, ct);

    public Task GarantirAsync(CancellationToken ct = default) =>
        ExecuteProcedureAsync("CALL sp_configuracao_garantir()", null, ct);

    public Task AtualizarAsync(Configuracao c, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_configuracao_atualizar(@p_campo_inicial, @p_aparencia, @p_template_ativo, @p_template_html, @p_template_versao, @p_taxa, @p_itens, @p_itens_precos, @p_itens_relatorios, @p_itens_republicacao, @p_atualizado_em)",
            new
            {
                p_campo_inicial = c.CampoInicialCadastro,
                p_aparencia = c.Aparencia,
                p_template_ativo = c.TemplateAtivo,
                p_template_html = c.TemplateHtml,
                p_template_versao = c.TemplateVersao,
                p_taxa = c.TaxaVendaPercent,
                p_itens = c.ItensPorPagina,
                p_itens_precos = c.ItensPorPaginaPrecos,
                p_itens_relatorios = c.ItensPorPaginaRelatorios,
                p_itens_republicacao = c.ItensPorPaginaRepublicacao,
                p_atualizado_em = c.AtualizadoEm,
            }, ct);
}

public interface ICatalogoRepository
{
    Task<CatalogoConsulta?> BuscarAsync(string modo, string codigo, CancellationToken ct = default);
}

public sealed class CatalogoRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ICatalogoRepository
{
    public Task<CatalogoConsulta?> BuscarAsync(string modo, string codigo, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<CatalogoConsulta>(
            "SELECT * FROM sp_catalogo_buscar(@p_modo, @p_codigo)",
            new { p_modo = modo, p_codigo = codigo }, ct);
}

public interface IArquivoRepository
{
    Task<Arquivo?> ObterAsync(string key, CancellationToken ct = default);
    Task SalvarAsync(Arquivo arquivo, CancellationToken ct = default);
}

public sealed class ArquivoRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IArquivoRepository
{
    public Task<Arquivo?> ObterAsync(string key, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Arquivo>(
            "SELECT * FROM sp_arquivo_obter(@p_key)", new { p_key = key }, ct);

    public Task SalvarAsync(Arquivo a, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_arquivo_salvar(@p_key, @p_mime, @p_base64, @p_atualizado_em)",
            new
            {
                p_key = a.Key, p_mime = a.MimeType, p_base64 = a.ConteudoBase64,
                p_atualizado_em = a.AtualizadoEm,
            }, ct);
}

/// <summary>Contagens da plataforma (tela de status / integração).</summary>
public record ContagensSistema(
    long Lojas, long Usuarios, long Credenciais, long Anuncios,
    long Solicitacoes, long Catalogos, long Arquivos);

public interface ISistemaRepository
{
    Task<ContagensSistema> ContagensAsync(CancellationToken ct = default);
}

public sealed class SistemaRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), ISistemaRepository
{
    public async Task<ContagensSistema> ContagensAsync(CancellationToken ct = default)
    {
        var c = await QueryFunctionSingleOrDefaultAsync<ContagensSistema>(
            "SELECT * FROM sp_contagens()", null, ct);
        return c ?? new ContagensSistema(0, 0, 0, 0, 0, 0, 0);
    }
}
