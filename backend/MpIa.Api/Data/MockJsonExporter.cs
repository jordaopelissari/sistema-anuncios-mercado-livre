using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace MpIa.Api.Data;

/// <summary>
/// Exporta o estado do banco no MESMO formato do data/mock.json
/// (usado pela action getMockDocument — a tela Integração baixa o documento).
/// </summary>
public static class MockJsonExporter
{
    public static async Task<string> ExportarAsync(AppDbContext db)
    {
        var cfg = await db.Configuracoes.FindAsync(1);
        var doc = new JsonObject
        {
            ["versao"] = 1,
            ["atualizado_em"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            ["configuracoes"] = cfg is null ? null : new JsonObject
            {
                ["cadastro_start_field"] = cfg.CampoInicialCadastro,
                ["appearance"] = cfg.Aparencia,
                ["ad_template_enabled"] = cfg.TemplateAtivo,
                ["ad_template_html"] = cfg.TemplateHtml,
                ["ad_template_version"] = cfg.TemplateVersao,
                ["sales_fee_percent"] = cfg.TaxaVendaPercent,
                ["page_size"] = cfg.ItensPorPagina,
                ["price_page_size"] = cfg.ItensPorPaginaPrecos,
                ["report_page_size"] = cfg.ItensPorPaginaRelatorios,
                ["republish_page_size"] = cfg.ItensPorPaginaRepublicacao,
                ["mock_enabled"] = cfg.MockAtivo,
                ["api_endpoint"] = cfg.ApiEndpoint,
                ["mock_endpoint"] = cfg.MockEndpoint,
            },
            ["lojas"] = new JsonArray((await db.Lojas.ToListAsync()).Select(l => (JsonNode)new JsonObject
            {
                ["id"] = l.Id, ["name"] = l.Nome, ["tagline"] = l.Tagline,
                ["theme"] = l.Tema, ["logo"] = l.Logo,
                ["custom_logo_key"] = l.LogoPersonalizadoKey,
                ["manager_username"] = l.SuperUsuarioUsername,
                ["manager_email"] = l.SuperUsuarioEmail,
                ["manager_disabled"] = l.SuperUsuarioDesativado,
                ["active"] = l.Ativa, ["inactive_reason"] = l.MotivoInativa,
                ["photo_limit_per_ad"] = l.LimiteFotosPorAnuncio,
                ["photo_limit_max"] = l.LimiteMaximoFotos,
                ["ai_confidence_threshold"] = l.IndiceConfiancaIa,
            }).ToArray()),
            ["usuarios"] = new JsonArray((await db.Liberacoes.ToListAsync()).Select(u => (JsonNode)new JsonObject
            {
                ["store_id"] = u.LojaId, ["username"] = u.Username, ["email"] = u.Email,
                ["create_ads"] = u.CriarAnuncios,
                ["publish_ads"] = u.PublicarAnuncios, ["change_price"] = u.AlterarPreco,
                ["edit_identity"] = u.EditarIdentidade, ["edit_banner"] = u.EditarBanner,
                ["edit_margin"] = u.EditarMargem, ["edit_photo_limit"] = u.EditarLimiteFotos,
                ["edit_ai_threshold"] = u.EditarIndiceIa,
                ["validate_price"] = u.ValidarPreco,
                ["view_reports"] = u.VerRelatorios,
            }).ToArray()),
            ["credenciais"] = new JsonArray((await db.Credenciais.ToListAsync()).Select(c => (JsonNode)new JsonObject
            {
                ["username"] = c.Username, ["store_id"] = c.LojaId,
                ["papel"] = c.Papel, ["senha_hash"] = c.SenhaHash,
            }).ToArray()),
            ["anuncios"] = new JsonArray((await db.Anuncios.ToListAsync()).Select(a => (JsonNode)new JsonObject
            {
                ["id"] = a.Id, ["store_id"] = a.LojaId, ["title"] = a.Titulo,
                ["photo_key"] = a.FotoKey, ["price"] = a.Preco, ["stock"] = a.Estoque,
                ["sku"] = a.Sku, ["barcode"] = a.CodigoBarras,
                ["part_number"] = a.PartNumber, ["oem_code"] = a.CodigoOem,
                ["ml_id"] = a.MlId, ["stage"] = a.Estagio, ["notes"] = a.Observacoes,
                ["template_version"] = a.TemplateVersao,
                ["template_enabled"] = a.TemplateAtivo,
                ["template_republished_at"] = a.TemplateRepublicadoEm is null
                    ? null : a.TemplateRepublicadoEm.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                ["market_price"] = a.PrecoMercado,
                ["ml_sync_status"] = a.MlSyncStatus, ["ml_sync_message"] = a.MlSyncMensagem,
            }).ToArray()),
            ["imagens"] = await ExportarImagensAsync(db),
        };
        return doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    // As imagens em base64 que moram na tabela arquivos, de volta ao
    // documento no mesmo formato em que o importer as leu.
    private static async Task<JsonObject> ExportarImagensAsync(AppDbContext db)
    {
        var arquivos = await db.Arquivos.ToListAsync();
        JsonObject Grupo(string prefixo) => new(arquivos
            .Where(a => a.Key.StartsWith(prefixo))
            .Select(a => new KeyValuePair<string, JsonNode?>(
                a.Key[prefixo.Length..],
                new JsonObject
                {
                    ["mime"] = a.MimeType,
                    ["mime_type"] = a.MimeType,
                    ["base64"] = a.ConteudoBase64,
                })));
        var personalizados = new JsonObject();
        foreach (var a in arquivos.Where(a => a.Key.StartsWith("logos/")))
            personalizados[a.Key["logos/".Length..]] = a.ConteudoBase64;
        return new JsonObject
        {
            ["logos_personalizados"] = personalizados,
            ["fotos_exemplo"] = Grupo("fotos/"),
            ["logos_padrao"] = Grupo("logos-padrao/"),
        };
    }
}
