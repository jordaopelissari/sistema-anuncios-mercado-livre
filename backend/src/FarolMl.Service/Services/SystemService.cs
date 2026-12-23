using AutoMapper;
using FarolMl.Domain;
using Microsoft.Extensions.Configuration;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class SystemService(
    ISystemRepository system,
    IMapper mapper,
    IConfiguration config,
    ICacheService cache,
    IMlOutboxRepository outbox) : ISystemService
{
    private string Mode =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true)
            ? "mock" : "real";

    public IntegrationDto GetIntegration() => new(
        config["Api:BaseUrl"] ?? "http://localhost:5080",
        (config["Keycloak:Url"] ?? "http://localhost:8080") + "/realms/" + (config["Keycloak:Realm"] ?? "MP-IA"),
        cache.IsRedisActive,
        Mode);

    public async Task<StatusResponseDto> GetStatusAsync(CancellationToken ct = default)
    {
        StatusStepDto step(string key, string label, string status, string detail) =>
            new(key, label, status, detail);
        var counts = await system.GetCountsAsync(ct);
        return new StatusResponseDto(Mode,
        [
            step("banco", "PostgreSQL conectado", "ok",
                $"Dapper + stored procedures — {counts.Ads} anúncios, {counts.Companies} lojas."),
            step("auth", "Autenticação", "ok",
                "Bearer JWT do Keycloak (realm MP-IA); a página de login é a do Keycloak, com redefinição de senha por e-mail."),
            step("antiforgery", "Antiforgery", "ok",
                "Token real em GET /api/v1/antiforgery/token (cookie + header X-XSRF-TOKEN), validado em toda escrita."),
            step("cache", "Cache", cache.IsRedisActive ? "ok" : "pulado",
                cache.IsRedisActive
                    ? "Redis conectado — configurações, lojas e contagens cacheadas (pronto para Kubernetes)."
                    : "Redis não configurado — cache em memória do processo."),
            step("mercado_livre", "Mercado Livre",
                config.GetValue("MercadoLivre:UseLocalIntegration", true) ? "mock" : "ok",
                config.GetValue("MercadoLivre:UseLocalIntegration", true)
                    ? "Integração local/mock ativa (MercadoLivre:UseLocalIntegration=true): catálogo, disputa de preço e perguntas vêm do backend, sem chamada ao Mercado Livre."
                    : "Integração real com a API do Mercado Livre (UseLocalIntegration=false)."),
            step("ia", "IA de catalogação", "mock",
                "Identificação simulada pela base de consulta (ICatalogAiService)."),
        ]);
    }

    public Task<IReadOnlyList<OutboxCommandStatusDto>> GetOutboxAsync(
        CancellationToken ct = default) =>
        outbox.ListRecentAsync(50, ct);

    public async Task<CountsDto> GetCountsAsync(CancellationToken ct = default)
    {
        var counts = await system.GetCountsAsync(ct);
        return mapper.Map<CountsDto>(counts);
    }

    public async Task<(int Companies, int Users, int Ads)> SeedPlatformAsync(CancellationToken ct = default)
    {

        var counts = await system.GetCountsAsync(ct);
        return ((int)counts.Companies, (int)counts.Users, (int)counts.Ads);
    }
}
