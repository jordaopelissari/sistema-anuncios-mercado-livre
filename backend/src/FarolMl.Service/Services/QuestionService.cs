using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Service.ExternalServices.MercadoLivre;

namespace FarolMl.Service.Services;

public sealed class QuestionService(
    IMercadoLivreRepository ml,
    IMercadoLivreOutboxService outbox) : IQuestionService
{
    private static QuestionDto ToDto(QuestionRow row) => new(
        row.Id, row.AdId, row.AdTitle, row.PhotoKey, row.BuyerUsername,
        row.QuestionText, row.Status, row.CreatedAt, row.AnswerText,
        row.AnsweredBy, row.AnswerSource, row.AnsweredAt,
        row.AnswerSyncStatus, row.AnswerSyncMessage);

    public async Task<QuestionsResponseDto> ListAsync(
        Guid companyId, string status, int offset, int limit,
        CancellationToken ct = default)
    {

        var (rows, total, pending) = await ml.ListQuestionsAsync(
            companyId, status == "all" ? "" : status, offset, limit, ct);
        return new QuestionsResponseDto(
            rows.Select(ToDto).ToList(), total, pending);
    }

    public async Task<IReadOnlyList<QuestionDto>> HistoryAsync(
        Guid companyId, Guid adId, string buyerUsername,
        CancellationToken ct = default)
    {
        var rows = await ml.ListQuestionHistoryAsync(
            companyId, adId, buyerUsername, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<QuestionDto> AnswerAsync(
        Guid questionId, string username, AnswerQuestionDto dto,
        IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var text = (dto.AnswerText ?? "").Trim();
        if (text.Length == 0)
            throw new AppException("Escreva a resposta antes de enviar.");
        var question = await GetOwnedAsync(
            questionId, allowedStoreIds, ct);
        if (dto.CompanyId != Guid.Empty && dto.CompanyId != question.CompanyId)
            throw new AppException("Pergunta de outra loja.", "forbidden", 403);

        await outbox.EnqueueAnswerQuestionAsync(
            question.CompanyId,
            new AnswerQuestionCommandPayload(
                Guid.CreateVersion7(), questionId, question.MlQuestionId,
                text, username,
                dto.Source == "ai_suggestion" ? "ai_suggestion" : "manual"),
            ct);
        await ml.SetQuestionAnswerSyncAsync(
            questionId, "pendente",
            "Resposta na fila de envio ao Mercado Livre.", ct);
        var updated = await ml.GetQuestionAsync(questionId, ct)
            ?? throw new AppException("Pergunta não encontrada.", "not_found", 404);
        return ToDto(updated);
    }

    public async Task<AnswerSuggestionDto> SuggestAnswerAsync(
        Guid questionId, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct = default)
    {
        var question = await GetOwnedAsync(
            questionId, allowedStoreIds, ct);
        var text = question.QuestionText.ToLowerInvariant();

        if (ContainsAny(text, "desconto", "negoci", "menor preço", "abaixa"))
            return new AnswerSuggestionDto("", 0.2, "negociacao", true,
                "Negociação de preço é decisão humana — a IA não sugere valor.");
        if (ContainsAny(text, "garantia", "estado", "recondicionad", "defeito"))
            return new AnswerSuggestionDto("", 0.3, "condicao_garantia", true,
                "Garantia e estado da peça precisam da confirmação de quem conhece o estoque.");
        if (ContainsAny(text, "serve", "aplicação", "compatível", "ano"))
            return new AnswerSuggestionDto(
                $"Olá! Sobre \"{question.AdTitle}\": confira ano e versão do " +
                "seu veículo na descrição do anúncio — se o seu modelo estiver " +
                "listado, serve sim. Se quiser, me passe ano e versão que eu confirmo.",
                0.72, "aplicacao", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        if (ContainsAny(text, "frete", "entrega", "prazo", "envio"))
            return new AnswerSuggestionDto(
                "Olá! O prazo e o valor do frete aparecem na página do anúncio " +
                "informando seu CEP — postamos em até 1 dia útil após a compra.",
                0.8, "frete", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        if (ContainsAny(text, "original", "marca", "fabricante"))
            return new AnswerSuggestionDto(
                $"Olá! O anúncio \"{question.AdTitle}\" traz marca e especificações " +
                "na descrição. Se precisar do código da peça, me avise que confirmo no estoque.",
                0.68, "originalidade", false,
                "Sugestão gerada a partir do anúncio. Leia e ajuste antes de enviar.");
        return new AnswerSuggestionDto(
            "Olá! Obrigado pela pergunta. Vou confirmar essa informação no " +
            "estoque e já te respondo por aqui.",
            0.45, "geral", false,
            "Sugestão genérica de baixa confiança — prefira escrever a resposta.");
    }

    private async Task<QuestionRow> GetOwnedAsync(
        Guid questionId, IReadOnlyCollection<Guid>? allowedStoreIds,
        CancellationToken ct)
    {
        var question = await ml.GetQuestionAsync(questionId, ct);
        if (question is null
            || (allowedStoreIds is not null
                && !allowedStoreIds.Contains(question.CompanyId)))
            throw new AppException(
                "Pergunta não encontrada.", "not_found", 404);
        return question;
    }

    private static bool ContainsAny(string text, params string[] needles) =>
        needles.Any(text.Contains);
}
