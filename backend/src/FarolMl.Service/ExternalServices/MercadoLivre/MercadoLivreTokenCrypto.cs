using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreTokenCrypto(IConfiguration config) : IMercadoLivreTokenCrypto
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

            throw new AppException(
                "Não foi possível abrir o token da loja (chave trocada?): " +
                "reconecte o Mercado Livre.");
        }
        return Encoding.UTF8.GetString(plain);
    }

    public string SignState(Guid companyId, string username, string nonce)
    {
        if (nonce.Length < 32)
            throw new AppException("State do OAuth inválido.");
        var expiry = DateTimeOffset.UtcNow.AddMinutes(15)
            .ToUnixTimeSeconds();
        var payload = string.Join("|", companyId, username, nonce, expiry);
        var signature = HMACSHA256.HashData(
            SigningKey(), Encoding.UTF8.GetBytes(payload));
        return Base64Url(Encoding.UTF8.GetBytes(payload)) + "." +
               Base64Url(signature);
    }

    public (Guid CompanyId, string Username, string Nonce) VerifyState(
        string state)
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
        if (!Guid.TryParse(fields[0], out var companyId))
            throw new AppException("State do OAuth inválido.");
        return (companyId, fields[1], fields[2]);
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
