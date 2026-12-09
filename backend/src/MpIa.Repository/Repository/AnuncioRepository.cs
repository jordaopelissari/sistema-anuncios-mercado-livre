using Dapper;
using MpIa.Domain;

namespace MpIa.Repository;

/// <summary>Contagens da lista de cards de uma loja.</summary>
public record ContagensAnuncios(
    long Fotos, long Cadastro, long Revisao, long Publicado,
    long Pausado, long Finalizado, long Total, long Filtrado);

/// <summary>Uma linha da análise de preços (função sp_precos_analise).</summary>
public record PrecoAnaliseRow(
    int Id, string Titulo, string? FotoKey, string? MlId, string Estagio,
    decimal Preco, decimal? PrecoMercado, string? MlSyncStatus,
    string? MlSyncMensagem, DateTime AtualizadoEm);

/// <summary>Um item do resultado da republicação em massa.</summary>
public record RepublicacaoItem(int Id, bool Republicado, string Mensagem);

public interface IAnuncioRepository
{
    Task<Anuncio?> ObterAsync(int id, CancellationToken ct = default);
    Task<(IReadOnlyList<Anuncio> Ads, ContagensAnuncios Contagens)> ListarAsync(
        string lojaId, string? stage, string? search, string? sort,
        int offset, int? limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Anuncio> Ads, long Total)> RelatorioAsync(
        string lojaId, string report, string? sort,
        int offset, int limit, CancellationToken ct = default);
    Task<(IReadOnlyList<Anuncio> Ads, long Total)> FilaRepublicacaoAsync(
        string lojaId, string? sort, int offset, int limit,
        CancellationToken ct = default);
    Task<long> ContarRepublicacaoAsync(string lojaId, CancellationToken ct = default);
    Task<IReadOnlyList<RepublicacaoItem>> RepublicarLoteAsync(
        string lojaId, IReadOnlyList<int> ids, int versao, bool ativo,
        DateTime agora, CancellationToken ct = default);
    Task<IReadOnlyList<PrecoAnaliseRow>> PrecosAnaliseAsync(
        string lojaId, CancellationToken ct = default);
    Task<int> CriarAsync(Anuncio anuncio, CancellationToken ct = default);
    Task AtualizarAsync(Anuncio anuncio, CancellationToken ct = default);
    Task ExcluirAsync(int id, CancellationToken ct = default);
    Task DefinirPrecoMercadoAsync(int id, decimal precoMercado, CancellationToken ct = default);
    Task DefinirPrecoAsync(int id, decimal preco, string? mlSyncStatus,
        string? mlSyncMensagem, DateTime agora, CancellationToken ct = default);
}

public sealed class AnuncioRepository(IDbConnectionFactory factory)
    : RepositoryBase(factory), IAnuncioRepository
{
    public Task<Anuncio?> ObterAsync(int id, CancellationToken ct = default) =>
        QueryFunctionSingleOrDefaultAsync<Anuncio>(
            "SELECT * FROM sp_anuncio_obter(@id)", new { id }, ct);

    public async Task<(IReadOnlyList<Anuncio> Ads, ContagensAnuncios Contagens)> ListarAsync(
        string lojaId, string? stage, string? search, string? sort,
        int offset, int? limit, CancellationToken ct = default)
    {
        var ads = await QueryFunctionAsync<Anuncio>(
            "SELECT * FROM sp_anuncios_listar(@lojaId, @stage, @search, @sort, @offset, @limit)",
            new { lojaId, stage, search, sort, offset, limit }, ct);
        var contagens = await QueryFunctionSingleOrDefaultAsync<ContagensAnuncios>(
            "SELECT * FROM sp_anuncios_contagens(@lojaId, @stage, @search)",
            new { lojaId, stage, search }, ct);
        return (ads.ToList(), contagens
            ?? new ContagensAnuncios(0, 0, 0, 0, 0, 0, 0, 0));
    }

    public async Task<(IReadOnlyList<Anuncio> Ads, long Total)> RelatorioAsync(
        string lojaId, string report, string? sort,
        int offset, int limit, CancellationToken ct = default)
    {
        var ads = await QueryFunctionAsync<Anuncio>(
            "SELECT * FROM sp_anuncios_relatorio(@lojaId, @report, @sort, @offset, @limit)",
            new { lojaId, report, sort, offset, limit }, ct);
        var total = await QueryFunctionScalarAsync<long>(
            "SELECT sp_anuncios_relatorio_total(@lojaId, @report)",
            new { lojaId, report }, ct);
        return (ads.ToList(), total);
    }

    public async Task<(IReadOnlyList<Anuncio> Ads, long Total)> FilaRepublicacaoAsync(
        string lojaId, string? sort, int offset, int limit,
        CancellationToken ct = default)
    {
        var ads = await QueryFunctionAsync<Anuncio>(
            "SELECT * FROM sp_anuncios_fila_republicacao(@lojaId, @sort, @offset, @limit)",
            new { lojaId, sort, offset, limit }, ct);
        var total = await QueryFunctionScalarAsync<long>(
            "SELECT sp_anuncios_fila_republicacao_total(@lojaId)",
            new { lojaId }, ct);
        return (ads.ToList(), total);
    }

    public Task<long> ContarRepublicacaoAsync(string lojaId, CancellationToken ct = default) =>
        QueryFunctionScalarAsync<long>(
            "SELECT sp_anuncios_contar_republicacao(@lojaId)",
            new { lojaId }, ct);

    public async Task<IReadOnlyList<RepublicacaoItem>> RepublicarLoteAsync(
        string lojaId, IReadOnlyList<int> ids, int versao, bool ativo,
        DateTime agora, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<RepublicacaoItem>(
            "SELECT * FROM sp_anuncios_republicar_lote(@lojaId, @ids, @versao, @ativo, @agora)",
            new { lojaId, ids = ids.ToArray(), versao, ativo, agora }, ct);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<PrecoAnaliseRow>> PrecosAnaliseAsync(
        string lojaId, CancellationToken ct = default)
    {
        var rows = await QueryFunctionAsync<PrecoAnaliseRow>(
            "SELECT * FROM sp_precos_analise(@lojaId)", new { lojaId }, ct);
        return rows.ToList();
    }

    public async Task<int> CriarAsync(Anuncio a, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("p_id", 0, System.Data.DbType.Int32,
            System.Data.ParameterDirection.InputOutput);
        p.Add("p_loja", a.LojaId);
        p.Add("p_titulo", a.Titulo);
        p.Add("p_foto_key", a.FotoKey);
        p.Add("p_preco", a.Preco);
        p.Add("p_estoque", a.Estoque);
        p.Add("p_sku", a.Sku);
        p.Add("p_codigo_barras", a.CodigoBarras);
        p.Add("p_part_number", a.PartNumber);
        p.Add("p_codigo_oem", a.CodigoOem);
        p.Add("p_ml_id", a.MlId);
        p.Add("p_estagio", a.Estagio);
        p.Add("p_observacoes", a.Observacoes);
        p.Add("p_criado_em", a.CriadoEm);
        p.Add("p_atualizado_em", a.AtualizadoEm);
        await ExecuteProcedureAsync(
            "CALL sp_anuncio_criar(@p_id, @p_loja, @p_titulo, @p_foto_key, @p_preco, @p_estoque, @p_sku, @p_codigo_barras, @p_part_number, @p_codigo_oem, @p_ml_id, @p_estagio, @p_observacoes, @p_criado_em, @p_atualizado_em)",
            p, ct);
        return p.Get<int>("p_id");
    }

    public Task AtualizarAsync(Anuncio a, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_anuncio_atualizar(@p_id, @p_loja, @p_titulo, @p_foto_key, @p_preco, @p_estoque, @p_sku, @p_codigo_barras, @p_part_number, @p_codigo_oem, @p_ml_id, @p_estagio, @p_observacoes, @p_template_versao, @p_template_ativo, @p_template_republicado_em, @p_preco_mercado, @p_ml_sync_status, @p_ml_sync_mensagem, @p_atualizado_em)",
            new
            {
                p_id = a.Id, p_loja = a.LojaId, p_titulo = a.Titulo,
                p_foto_key = a.FotoKey, p_preco = a.Preco, p_estoque = a.Estoque,
                p_sku = a.Sku, p_codigo_barras = a.CodigoBarras,
                p_part_number = a.PartNumber, p_codigo_oem = a.CodigoOem,
                p_ml_id = a.MlId, p_estagio = a.Estagio,
                p_observacoes = a.Observacoes,
                p_template_versao = a.TemplateVersao,
                p_template_ativo = a.TemplateAtivo,
                p_template_republicado_em = a.TemplateRepublicadoEm,
                p_preco_mercado = a.PrecoMercado,
                p_ml_sync_status = a.MlSyncStatus,
                p_ml_sync_mensagem = a.MlSyncMensagem,
                p_atualizado_em = a.AtualizadoEm,
            }, ct);

    public Task ExcluirAsync(int id, CancellationToken ct = default) =>
        ExecuteProcedureAsync("CALL sp_anuncio_excluir(@p_id)", new { p_id = id }, ct);

    public Task DefinirPrecoMercadoAsync(int id, decimal precoMercado, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_anuncio_definir_preco_mercado(@p_id, @p_preco_mercado)",
            new { p_id = id, p_preco_mercado = precoMercado }, ct);

    public Task DefinirPrecoAsync(int id, decimal preco, string? mlSyncStatus,
        string? mlSyncMensagem, DateTime agora, CancellationToken ct = default) =>
        ExecuteProcedureAsync(
            "CALL sp_anuncio_definir_preco(@p_id, @p_preco, @p_ml_sync_status, @p_ml_sync_mensagem, @p_atualizado_em)",
            new
            {
                p_id = id, p_preco = preco,
                p_ml_sync_status = mlSyncStatus,
                p_ml_sync_mensagem = mlSyncMensagem,
                p_atualizado_em = agora,
            }, ct);
}
