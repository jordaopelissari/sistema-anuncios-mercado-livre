using System.Text.RegularExpressions;

namespace FarolMl.Domain;

public static partial class PostSaleMessageRules
{
    public const int MaxTextLength = 350;

    public static string ValidateText(string? text)
    {
        var clean = (text ?? "").Trim();
        if (clean.Length == 0)
            throw new AppException(
                "Escreva a mensagem antes de enviar.");
        if (clean.Length > MaxTextLength)
            throw new AppException(
                $"A mensagem pós-venda do Mercado Livre tem limite de " +
                $"{MaxTextLength} caracteres; a sua tem {clean.Length}. " +
                "Encurte e tente de novo.");
        if (ExternalContactRegex().IsMatch(clean))
            throw new AppException(
                "O Mercado Livre modera o pós-venda e pode bloquear " +
                "mensagem com link, e-mail ou rede social. Tire o " +
                "contato externo e tente de novo.");
        return clean;
    }

    public static string PackIdOrOrderId(string packId, string orderId) =>
        packId.Trim().Length > 0 && packId.Trim() != "0"
            ? packId.Trim()
            : orderId.Trim();

    public static string Direction(
        long senderUserId, long sellerId, long buyerId)
    {
        if (sellerId != 0 && senderUserId == sellerId)
            return "seller";
        if (buyerId != 0 && senderUserId == buyerId)
            return "buyer";
        return "agent";
    }

    public static long RecipientForReply(
        long conversationRecipientUserId, long buyerId) =>
        conversationRecipientUserId != 0
            ? conversationRecipientUserId
            : buyerId;

    [GeneratedRegex(
        @"(https?://|www\.|[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}|" +
        @"\b(?:instagram|facebook|whatsapp|telegram|tiktok)\s*[:@]?\s*@" +
        @"[A-Za-z0-9._]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalContactRegex();
}
