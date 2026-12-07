using System.Security.Cryptography;
using System.Text;

namespace MpIa.Api.Services;

/// <summary>
/// Hash de senha. IMPORTANTE: o banco guarda SÓ o hash — nunca a senha.
///
/// Fórmula atual (simples, para o MVP/dev): SHA-256 hex de
/// "painel-ml-mvp-v1:senha" — a MESMA fórmula do mock anterior, então os
/// hashes importados do mock.json (e o seed em database/seed.sql, gerado
/// com ela) continuam valendo: ninguém precisa trocar de senha na migração.
/// Para produção, troque o corpo destes dois métodos por um algoritmo com
/// salt por usuário (BCrypt/Argon2/PBKDF2) — é o ÚNICO lugar a mudar.
/// </summary>
public static class SenhaService
{
    public static string Hash(string senha) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("painel-ml-mvp-v1:" + senha)))
            .ToLowerInvariant();

    public static bool Confere(string senha, string hashSalvo) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Hash(senha)),
            Encoding.UTF8.GetBytes(hashSalvo.ToLowerInvariant()));
}
