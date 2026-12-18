using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using MpIa.Domain;

namespace MpIa.Service;

// ─────────────────────────────────────────────────────────────────────────────
// Segredos da integração real, sem dependência nova (só BCL):
//
// - Refresh token criptografado com AES-GCM. A chave vem da variável de
//   ambiente MercadoLivre__TokenEncryptionKey (base64 de 32 bytes).
//   Formato gravado: base64(nonce[12] | tag[16] | ciphertext).
//   Sem a chave configurada, conectar/renovar falha com mensagem clara
//   — nunca grava token em claro como "fallback".
// - State do OAuth assinado com HMAC-SHA256 (company_id + username +
//   nonce + expiração). A chave de assinatura é derivada da mesma
//   variável (ou de MercadoLivre__StateSigningKey, se separada).
//   State adulterado/expirado não conecta loja nenhuma.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>AES-GCM encryption of the seller refresh token and the
/// signed OAuth state. Keys come from the environment, never versioned.</summary>
public sealed class MercadoLivreTokenCrypto(IConfiguration config)
{
    private byte[] EncryptionKey()
    {
        var raw = config["MercadoLivre:TokenEncryptionKey"] ?? "";
        if (raw.Length == 0)
            throw new AppException(
                "MercadoLivre:TokenEncryptionKey não configurada: defina a " +
                "variável de ambiente MercadoLivre__TokenEncryptionKey " +
                "(base64 de 32 bytes) para conectar a loja.");
        try
        {
            var key = Convert.FromBase64String(raw);
            if (key.Length != 32)
                throw new AppException(
                    "MercadoLivre:TokenEncryptionKey precisa ser base64 de " +
                    "32 bytes (AES-256).");
            return key;
        }
        catch (FormatException)
        {
            throw new AppException(
                "MercadoLivre:TokenEncryptionKey não é base64 válido.");
        }
    }

    private byte[] SigningKey()
    {
        var raw = config["MercadoLivre:StateSigningKey"] ?? "";
        if (raw.Length > 0)
        {
            try { return Convert.FromBase64String(raw); }
            catch (FormatException)
            {
                throw new AppException(
                    "MercadoLivre:StateSigningKey não é base64 válido.");
            }
        }
        // Derived from the encryption key with a domain separator, so a
        // single environment variable is enough to start.
        return SHA256.HashData(
            EncryptionKey().Concat(Encoding.UTF8.GetBytes(
                "|farolml-oauth-state|")).ToArray());
    }

    public string Encrypt(string plainText)
    {
        var key = EncryptionKey();
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(plainText);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        return Convert.ToBase64String(
            nonce.Concat(tag).Concat(cipher).ToArray());
    }

    public string Decrypt(string stored)
    {
        var key = EncryptionKey();
        byte[] all;
        try { all = Convert.FromBase64String(stored); }
        catch (FormatException)
        {
            throw new AppException(
                "Token da loja ilegível: reconecte o Mercado Livre.");
        }
        if (all.Length < 12 + 16)
            throw new AppException(
                "Token da loja ilegível: reconecte o Mercado Livre.");
        var nonce = all[..12];
        var tag = all[12..28];
        var cipher = all[28..];
        var plain = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
        }
        catch (CryptographicException)
        {
            // Wrong/rotated key or tampered value: the only safe answer
            // is asking the store to reconnect, never guessing.
            throw new AppException(
                "Não foi possível abrir o token da loja (chave trocada?): " +
                "reconecte o Mercado Livre.");
        }
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Signed OAuth state: company + who started it + nonce +
    /// expiry (15 min), HMAC-SHA256. The callback trusts nothing else
    /// to decide which company the seller token belongs to.</summary>
    public string SignState(string companyId, string username)
    {
        var nonce = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(16));
        var expiry = DateTimeOffset.UtcNow.AddMinutes(15)
            .ToUnixTimeSeconds();
        var payload = string.Join("|", companyId, username, nonce, expiry);
        var signature = HMACSHA256.HashData(
            SigningKey(), Encoding.UTF8.GetBytes(payload));
        return Base64Url(Encoding.UTF8.GetBytes(payload)) + "." +
               Base64Url(signature);
    }

    public (string CompanyId, string Username) VerifyState(string state)
    {
        var parts = (state ?? "").Split('.');
        if (parts.Length != 2)
            throw new AppException("State do OAuth inválido.");
        string payload;
        byte[] signature;
        try
        {
            payload = Encoding.UTF8.GetString(FromBase64Url(parts[0]));
            signature = FromBase64Url(parts[1]);
        }
        catch (FormatException)
        {
            throw new AppException("State do OAuth inválido.");
        }
        var expected = HMACSHA256.HashData(
            SigningKey(), Encoding.UTF8.GetBytes(payload));
        if (!CryptographicOperations.FixedTimeEquals(expected, signature))
            throw new AppException("State do OAuth inválido.");
        var fields = payload.Split('|');
        if (fields.Length != 4
            || !long.TryParse(fields[3], out var expiry)
            || DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expiry)
            throw new AppException(
                "Link de conexão expirado: comece de novo pela tela " +
                "de conexão do Mercado Livre.");
        return (fields[0], fields[1]);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(
            padded.Length + (4 - padded.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }
}
