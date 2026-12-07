using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MpIa.Api.Domain;

namespace MpIa.Api.Data;

/// <summary>
/// Importa o documento do mock (data/mock.json — o MESMO arquivo que o
/// front/mock TypeScript usava) para dentro do PostgreSQL. Roda na subida
/// da API quando o banco está vazio, e na action importMockDocument.
/// É a ponte de migração: nada do estado atual se perde.
/// </summary>
public static class MockJsonImporter
{
    public static async Task ImportarAsync(AppDbContext db, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;

        // Limpa tudo (a importação substitui o estado, como no mock).
        await db.Database.ExecuteSqlRawAsync(
            "DELETE FROM anuncios; DELETE FROM liberacoes_usuario; DELETE FROM credenciais;" +
            "DELETE FROM solicitacoes_credencial; DELETE FROM lojas; DELETE FROM catalogo_consulta;" +
            "DELETE FROM arquivos; DELETE FROM configuracoes;");

        if (r.TryGetProperty("configuracoes", out var cfg))
        {
            db.Configuracoes.Add(new Configuracao
            {
                Id = 1,
                CampoInicialCadastro = S(cfg, "cadastro_start_field") ?? "fotos",
                Aparencia = S(cfg, "appearance") ?? "branco",
                TemplateAtivo = B(cfg, "ad_template_enabled") ?? true,
                TemplateHtml = S(cfg, "ad_template_html"),
                TemplateVersao = I(cfg, "ad_template_version") ?? 1,
                TaxaVendaPercent = D(cfg, "sales_fee_percent") ?? 17m,
                // page_size (10/20/50); documentos antigos traziam
                // publications_count (5/10/20) — só 10/20/50 valem.
                ItensPorPagina = new[] { 10, 20, 50 }.Contains(
                    I(cfg, "page_size") ?? I(cfg, "publications_count") ?? 10)
                    ? (I(cfg, "page_size") ?? I(cfg, "publications_count") ?? 10)
                    : 10,
                // price_page_size (5/10/15) — a paginação SEPARADA da
                // Análise de preços.
                ItensPorPaginaPrecos = new[] { 5, 10, 15 }.Contains(
                    I(cfg, "price_page_size") ?? 10)
                    ? (I(cfg, "price_page_size") ?? 10)
                    : 10,
                // report_page_size (10/20/50) — a TERCEIRA paginação
                // separada, a da lista de Relatórios.
                ItensPorPaginaRelatorios = new[] { 10, 20, 50 }.Contains(
                    I(cfg, "report_page_size") ?? 10)
                    ? (I(cfg, "report_page_size") ?? 10)
                    : 10,
                // republish_page_size (10/20/50) — a QUARTA paginação
                // separada, a da fila de republicação (também o lote
                // de cada republicação). Documento antigo não traz a
                // chave: vale o padrão 10.
                ItensPorPaginaRepublicacao = new[] { 10, 20, 50 }.Contains(
                    I(cfg, "republish_page_size") ?? 10)
                    ? (I(cfg, "republish_page_size") ?? 10)
                    : 10,
                MockAtivo = B(cfg, "mock_enabled") ?? true,
                ApiEndpoint = S(cfg, "api_endpoint"),
                MockEndpoint = S(cfg, "mock_endpoint"),
            });
        }

        if (r.TryGetProperty("lojas", out var lojas))
            foreach (var l in lojas.EnumerateArray())
                db.Lojas.Add(new Loja
                {
                    Id = S(l, "id")!,
                    Nome = S(l, "name") ?? "",
                    Tagline = S(l, "tagline") ?? "",
                    Tema = S(l, "theme") ?? "preto",
                    Logo = S(l, "logo") ?? "exemplo",
                    LogoPersonalizadoKey = S(l, "custom_logo_key"),
                    SuperUsuarioUsername = S(l, "manager_username") ?? "",
                    SuperUsuarioEmail = S(l, "manager_email"),
                    SuperUsuarioDesativado = B(l, "manager_disabled") ?? false,
                    Ativa = B(l, "active") ?? true,
                    MotivoInativa = S(l, "inactive_reason"),
                    LimiteFotosPorAnuncio = I(l, "photo_limit_per_ad") ?? 50,
                    LimiteMaximoFotos = I(l, "photo_limit_max") ?? 50,
                    IndiceConfiancaIa = (double?)DD(l, "ai_confidence_threshold") ?? 0.65,
                });

        // Lojas que só existem nos padrões do documento (ex.: Veste Bem,
        // sem usuários nem anúncios) também entram — a tela de lojas do
        // admin precisa delas para cadastrar o primeiro super usuário.
        if (r.TryGetProperty("padroes", out var padroes) &&
            padroes.TryGetProperty("lojas", out var lojasPadrao))
        {
            var ids = db.Lojas.Local.Select(l => l.Id).ToHashSet();
            foreach (var l in lojasPadrao.EnumerateArray())
            {
                var id = S(l, "id")!;
                if (ids.Contains(id)) continue;
                db.Lojas.Add(new Loja
                {
                    Id = id,
                    Nome = S(l, "name") ?? "",
                    Tagline = S(l, "tagline") ?? "",
                    Tema = S(l, "theme") ?? "preto",
                    Logo = S(l, "logo") ?? "sem-logo",
                    SuperUsuarioUsername = S(l, "manager_username") ?? "",
                    SuperUsuarioEmail = S(l, "manager_email"),
                    LimiteFotosPorAnuncio = I(l, "photo_limit_per_ad") ?? 50,
                    LimiteMaximoFotos = I(l, "photo_limit_max") ?? 50,
                    IndiceConfiancaIa = (double?)DD(l, "ai_confidence_threshold") ?? 0.65,
                });
            }
        }

        if (r.TryGetProperty("usuarios", out var usuarios))
            foreach (var u in usuarios.EnumerateArray())
                db.Liberacoes.Add(new LiberacaoUsuario
                {
                    LojaId = S(u, "store_id")!,
                    Username = S(u, "username")!,
                    Email = S(u, "email"),
                    CriarAnuncios = B(u, "create_ads") ?? false,
                    PublicarAnuncios = B(u, "publish_ads") ?? false,
                    AlterarPreco = B(u, "change_price") ?? false,
                    EditarIdentidade = B(u, "edit_identity") ?? false,
                    EditarBanner = B(u, "edit_banner") ?? false,
                    EditarMargem = B(u, "edit_margin") ?? false,
                    EditarLimiteFotos = B(u, "edit_photo_limit") ?? false,
                    EditarIndiceIa = B(u, "edit_ai_threshold") ?? false,
                    ValidarPreco = B(u, "validate_price") ?? false,
                    VerRelatorios = B(u, "view_reports") ?? false,
                    AtualizadoEm = DT(u, "updated_at"),
                });

        if (r.TryGetProperty("credenciais", out var creds))
            foreach (var c in creds.EnumerateArray())
                db.Credenciais.Add(new Credencial
                {
                    Username = S(c, "username")!,
                    LojaId = S(c, "store_id"),
                    Papel = S(c, "papel") ?? "comum",
                    SenhaHash = S(c, "senha_hash") ?? "",
                });

        if (r.TryGetProperty("anuncios", out var anuncios))
            foreach (var a in anuncios.EnumerateArray())
                db.Anuncios.Add(new Anuncio
                {
                    // Id é gerado pelo banco; a ordem de entrada é a do documento.
                    LojaId = S(a, "store_id")!,
                    Titulo = S(a, "title") ?? "",
                    FotoKey = S(a, "photo_key"),
                    Preco = D(a, "price"),
                    Estoque = I(a, "stock"),
                    Sku = S(a, "sku"),
                    CodigoBarras = S(a, "barcode"),
                    PartNumber = S(a, "part_number"),
                    CodigoOem = S(a, "oem_code"),
                    MlId = S(a, "ml_id"),
                    Estagio = S(a, "stage") ?? "fotos",
                    Observacoes = S(a, "notes"),
                    TemplateVersao = I(a, "template_version"),
                    TemplateAtivo = B(a, "template_enabled"),
                    TemplateRepublicadoEm = DT(a, "template_republished_at"),
                    PrecoMercado = D(a, "market_price"),
                    MlSyncStatus = S(a, "ml_sync_status"),
                    MlSyncMensagem = S(a, "ml_sync_message"),
                    CriadoEm = DT(a, "created_at") ?? DateTime.UtcNow,
                    AtualizadoEm = DT(a, "updated_at") ?? DateTime.UtcNow,
                });

        if (r.TryGetProperty("catalogos", out var cat) &&
            cat.TryGetProperty("consulta_codigos", out var consulta))
            foreach (var c in consulta.EnumerateArray())
                db.CatalogoConsulta.Add(new CatalogoConsulta
                {
                    Sku = S(c, "sku") ?? "",
                    CodigoBarras = S(c, "barcode") ?? "",
                    Titulo = S(c, "title") ?? "",
                    Veiculo = S(c, "vehicle") ?? "",
                    Anos = S(c, "years") ?? "",
                    Lado = S(c, "side") ?? "",
                    Condicao = S(c, "condition") ?? "",
                    PartNumber = S(c, "partNumber") ?? "",
                    Oem = S(c, "oem") ?? "",
                    Preco = D(c, "price") ?? 0m,
                    Estoque = I(c, "stock") ?? 0,
                    FotoKey = S(c, "photoKey"),
                });

        if (r.TryGetProperty("imagens", out var imgs) &&
            imgs.TryGetProperty("logos_personalizados", out var logos))
            foreach (var logo in logos.EnumerateObject())
                db.Arquivos.Add(new Arquivo
                {
                    Key = "logos/" + logo.Name,
                    MimeType = "image/png",
                    ConteudoBase64 = logo.Value.ValueKind == JsonValueKind.String
                        ? logo.Value.GetString() ?? "" : logo.Value.ToString(),
                });

        // As fotos de exemplo e os logos padrao: o base64 mora no documento
        // (imagens.fotos_exemplo / imagens.logos_padrao, no formato
        // { mime, base64 }) e entra na tabela arquivos — a API serve cada
        // um em GET /arquivos/fotos/<key> e /arquivos/logos-padrao/<key>.
        ImportarImagens(db, imgs, "fotos_exemplo", "fotos/");
        ImportarImagens(db, imgs, "logos_padrao", "logos-padrao/");

        await db.SaveChangesAsync();
    }

    private static void ImportarImagens(AppDbContext db, JsonElement imagens, string secao, string prefixo)
    {
        if (!imagens.TryGetProperty(secao, out var mapa) || mapa.ValueKind != JsonValueKind.Object)
            return;
        foreach (var item in mapa.EnumerateObject())
        {
            if (item.Value.ValueKind != JsonValueKind.Object) continue;
            var base64 = S(item.Value, "base64");
            if (string.IsNullOrEmpty(base64)) continue;
            db.Arquivos.Add(new Arquivo
            {
                Key = prefixo + item.Name,
                MimeType = S(item.Value, "mime_type") ?? S(item.Value, "mime") ?? "image/png",
                ConteudoBase64 = base64,
            });
        }
    }

    // ── Leitores tolerantes (o documento pode não ter a seção/campo) ─────────
    private static string? S(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static bool? B(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False)
            ? v.GetBoolean() : null;
    private static int? I(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
    private static decimal? D(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;
    private static double? DD(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    private static DateTime? DT(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String &&
        DateTime.TryParse(v.GetString(), null,
            System.Globalization.DateTimeStyles.AdjustToUniversal, out var d) ? d : null;
}
