namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTokenCrypto
{
    string Encrypt(string plainText);
    string Decrypt(string stored);
    string SignState(string companyId, string username);
    (string CompanyId, string Username) VerifyState(string state);
}
