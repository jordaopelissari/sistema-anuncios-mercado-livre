namespace MpIa.Api.Common;

/// <summary>
/// Erro de regra de negócio/validação. O despachante de actions transforma
/// isto em HTTP 400 com { "error": "..." } — o formato que o front já lê.
/// </summary>
public class AppException(string mensagem) : Exception(mensagem);

/// <summary>Utilidades de senha/aleatoriedade compartilhadas.</summary>
public static class Aleatorio
{
    private const string AlfabetoSenha = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>
    /// Gera uma senha curta (no modo dev/mock: 3 caracteres, como combinado;
    /// em produção, configure Senhas:ComprimentoGerada para 12+).
    /// A senha em texto só é devolvida UMA vez, na resposta da action.
    /// </summary>
    public static string GerarSenha(int comprimento)
    {
        var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        var bytes = new byte[comprimento];
        rng.GetBytes(bytes);
        return string.Concat(bytes.Select(b => AlfabetoSenha[b % AlfabetoSenha.Length]));
    }
}
