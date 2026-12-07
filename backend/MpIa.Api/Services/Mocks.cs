namespace MpIa.Api.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Os mocks do BACKEND (não do front): tudo que dependeria do Mercado Livre
// ou de uma IA externa vive atrás destas interfaces. Hoje são simulações
// determinísticas; amanhã, troca-se a implementação sem tocar nas actions.
// ─────────────────────────────────────────────────────────────────────────────

public record ResultadoPublicacao(bool Atualizado, string? MlId, string Mensagem);
public record ResultadoIdentificacao(
    string Titulo, double Confianca, bool PrecisaSegundaOpiniao,
    string? PartNumber, string? Oem, string Observacao);

public interface IMercadoLivreService
{
    /// <summary>Publica/atualiza um anúncio no ML (mock: gera MLB e sincroniza).</summary>
    Task<ResultadoPublicacao> PublicarAsync(string titulo, decimal? preco);
    /// <summary>Comparáveis de preço no ML (mock: desvia do preço de mercado salvo).</summary>
    Task<(decimal Mercado, int Comparaveis)> CompararPrecoAsync(int anuncioId, decimal precoAtual, decimal? precoMercadoSalvo);
}

public class MercadoLivreMockService : IMercadoLivreService
{
    public Task<ResultadoPublicacao> PublicarAsync(string titulo, decimal? preco)
    {
        // Mock determinístico: 1 em cada 10 "falha" para exercitar a tela de
        // retorno "não alterado na publicação" — igual ao comportamento do MVP.
        var falha = Math.Abs(titulo.GetHashCode()) % 10 == 0;
        if (falha)
            return Task.FromResult(new ResultadoPublicacao(false, null,
                "Mock ML: a publicação não aceitou a alteração (simulação de retorno)."));
        var mlb = "MLB" + (1000000000 + Math.Abs(titulo.GetHashCode()) % 899999999);
        return Task.FromResult(new ResultadoPublicacao(true, mlb,
            "Mock ML: publicação atualizada (simulação — sem chamada real ao Mercado Livre)."));
    }

    public Task<(decimal, int)> CompararPrecoAsync(int anuncioId, decimal precoAtual, decimal? precoMercadoSalvo)
    {
        var mercado = precoMercadoSalvo ?? Math.Round(precoAtual * 1.03m, 2);
        return Task.FromResult((mercado, 5 + anuncioId % 12));
    }
}

/// <summary>
/// IA de catalogação (mock com ideia real):
///  1. Se a foto/SKU casar com a base de consulta, devolve o item com
///     confiança alta (0,92).
///  2. Senão, devolve uma sugestão genérica com confiança 0,50 — abaixo do
///     índice da loja (0,65), então a tela pede a "segunda opinião".
/// Para virar IA de verdade: implementar esta interface chamando um modelo
/// de visão (ex.: Azure OpenAI / GPT-4o) com a foto em base64 e o mesmo
/// formato de saída — nenhuma outra parte do sistema muda.
/// </summary>
public interface IIaCatalogacaoService
{
    Task<ResultadoIdentificacao> IdentificarAsync(string? fotoKey, string? sku);
}

public class IaCatalogacaoMockService(Data.AppDbContext db) : IIaCatalogacaoService
{
    public Task<ResultadoIdentificacao> IdentificarAsync(string? fotoKey, string? sku)
    {
        var item = db.CatalogoConsulta.FirstOrDefault(c =>
            (sku != null && c.Sku == sku) || (fotoKey != null && c.FotoKey == fotoKey));
        if (item is not null)
            return Task.FromResult(new ResultadoIdentificacao(
                item.Titulo, 0.92, false, item.PartNumber, item.Oem,
                "Mock IA: identificado pela base de consulta (SKU/foto conhecidos)."));
        return Task.FromResult(new ResultadoIdentificacao(
            "Peça não identificada automaticamente", 0.50, true, null, null,
            "Mock IA: confiança abaixo do índice — a tela deve pedir a segunda opinião."));
    }
}
