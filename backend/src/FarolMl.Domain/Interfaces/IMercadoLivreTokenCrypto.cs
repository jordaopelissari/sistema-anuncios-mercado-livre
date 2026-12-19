namespace FarolMl.Domain.Interfaces;

public interface IMercadoLivreTokenCrypto
{
    string Encrypt(string plainText);
    string Decrypt(string stored);
    string SignState(Guid companyId, string username);
    (Guid CompanyId, string Username) VerifyState(string state);
}
