using System.Security.Cryptography;
using System.Text;

using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public static class PasswordService
{
    public static string Hash(string password) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("painel-ml-mvp-v1:" + password)))
            .ToLowerInvariant();

    public static bool Verify(string password, string savedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Hash(password)),
            Encoding.UTF8.GetBytes(savedHash.ToLowerInvariant()));

    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string GeneratePassword(int length)
    {
        var bytes = RandomNumberGenerator.GetBytes(length);
        return new string(bytes.Select(b => Alphabet[b % Alphabet.Length]).ToArray());
    }
}
