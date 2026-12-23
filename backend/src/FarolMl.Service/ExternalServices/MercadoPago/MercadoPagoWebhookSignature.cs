using System.Security.Cryptography;
using System.Text;

namespace FarolMl.Service.ExternalServices.MercadoPago;

public static class MercadoPagoWebhookSignature
{
    public static bool IsValid(
        string secret, string signatureHeader, string requestId,
        string dataId, DateTimeOffset now)
    {
        if (secret.Length == 0 || signatureHeader.Length == 0
            || requestId.Length == 0 || dataId.Length == 0)
            return false;
        var parts = signatureHeader.Split(',')
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(
                pair => pair[0].Trim(),
                pair => pair[1].Trim(),
                StringComparer.OrdinalIgnoreCase);
        if (!parts.TryGetValue("ts", out var timestamp)
            || !parts.TryGetValue("v1", out var received)
            || !long.TryParse(timestamp, out var ts))
            return false;
        var sentAt = ts > 100_000_000_000
            ? DateTimeOffset.FromUnixTimeMilliseconds(ts)
            : DateTimeOffset.FromUnixTimeSeconds(ts);
        if (Math.Abs((now - sentAt).TotalMinutes) > 15)
            return false;
        var manifest =
            $"id:{dataId.ToLowerInvariant()};" +
            $"request-id:{requestId};ts:{timestamp};";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(manifest)))
            .ToLowerInvariant();
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var receivedBytes = Encoding.UTF8.GetBytes(
            received.ToLowerInvariant());
        return expectedBytes.Length == receivedBytes.Length
            && CryptographicOperations.FixedTimeEquals(
                expectedBytes, receivedBytes);
    }
}
