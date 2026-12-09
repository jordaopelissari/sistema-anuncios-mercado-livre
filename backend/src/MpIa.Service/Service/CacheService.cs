using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>
/// Cache da aplicação sobre <see cref="IDistributedCache"/>.
///
/// Provedor (Cache:Provider): "Redis" usa o StackExchange.Redis
/// (serviço `redis` no compose; ver README) e "Memory" usa o cache em
/// memória do processo. O Redis é o que permite rodar a API em várias
/// réplicas (Kubernetes futuro): o cache deixa de ser local e passa a
/// ser compartilhado. Sem Redis configurado, cai para memória com aviso
/// no log — nada quebra, só não há compartilhamento entre réplicas.
///
/// O que é cacheado (com invalidação na escrita):
/// - configurações globais ("configuracoes:global")
/// - lista de lojas ("lojas:todas") e banner por loja ("banner:{loja}")
/// - contagem da fila de republicação ("republicacao:contagem:{loja}", TTL curto)
/// Listas de anúncios NÃO são cacheadas: mudam a cada escrita e a
/// paginação já é no servidor.
/// </summary>
public sealed class CacheService(IDistributedCache cache, IConfiguration config)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public bool RedisAtivo =>
        string.Equals(config["Cache:Provider"], "Redis", StringComparison.OrdinalIgnoreCase);

    public async Task<T?> ObterAsync<T>(string chave, CancellationToken ct = default)
    {
        var bytes = await cache.GetAsync(chave, ct);
        if (bytes is null) return default;
        return JsonSerializer.Deserialize<T>(bytes, Json);
    }

    public async Task GravarAsync<T>(string chave, T valor,
        TimeSpan? expiracaoAbsoluta = null, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(valor, Json);
        await cache.SetAsync(chave, bytes, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiracaoAbsoluta ?? TimeSpan.FromMinutes(10),
        }, ct);
    }

    public async Task<T> ObterOuCriarAsync<T>(string chave,
        Func<Task<T>> fabrica, TimeSpan? expiracaoAbsoluta = null,
        CancellationToken ct = default)
    {
        var atual = await ObterAsync<T>(chave, ct);
        if (atual is not null) return atual;
        var novo = await fabrica();
        await GravarAsync(chave, novo, expiracaoAbsoluta, ct);
        return novo;
    }

    public Task InvalidarAsync(string chave, CancellationToken ct = default) =>
        cache.RemoveAsync(chave, ct);

    public static string ChaveConfiguracoes => "configuracoes:global";
    public static string ChaveLojas => "lojas:todas";
    public static string ChaveBanner(string lojaId) => $"banner:{lojaId}";
    public static string ChaveContagemRepublicacao(string lojaId) =>
        $"republicacao:contagem:{lojaId}";
}
