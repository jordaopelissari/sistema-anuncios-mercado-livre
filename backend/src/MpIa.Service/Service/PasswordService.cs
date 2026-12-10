using System.Security.Cryptography;
using System.Text;

namespace MpIa.Service;

/// <summary>
/// Password hash. IMPORTANT: the database stores ONLY the hash — never
/// the password.
///
/// Current formula (simple, for the MVP/dev): SHA-256 hex of
/// "painel-ml-mvp-v1:password" — the SAME formula as previous versions,
/// so the seed hashes (database/seed.sql) keep working: nobody needs to
/// change their password in the migration.
/// For production, swap the body of these two methods for a salted
/// per-user algorithm (BCrypt/Argon2/PBKDF2) — it is the ONLY place to
/// change.
/// </summary>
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

    /// <summary>Generates a random password (no ambiguous characters).
    /// Length: Passwords:GeneratedLength (3 in dev, as agreed in the MVP;
    /// in production, raise it to 12+).</summary>
    public static string GeneratePassword(int length)
    {
        var bytes = RandomNumberGenerator.GetBytes(length);
        return new string(bytes.Select(b => Alphabet[b % Alphabet.Length]).ToArray());
    }
}
