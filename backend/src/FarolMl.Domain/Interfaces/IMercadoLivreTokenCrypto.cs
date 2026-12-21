namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTokenCrypto
{
    string Encrypt(string plainText);
    string Decrypt(string stored);
    string SignState(Guid companyId, string username, string nonce);
    (Guid CompanyId, string Username, string Nonce) VerifyState(
        string state);
}
