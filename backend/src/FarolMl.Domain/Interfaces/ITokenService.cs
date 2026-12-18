namespace FarolMl.Domain.Interfaces;

public interface ITokenService
{
    string Issue(string username, string role);
}
