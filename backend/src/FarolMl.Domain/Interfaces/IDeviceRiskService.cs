namespace FarolMl.Domain.Interfaces;

public interface IDeviceRiskService
{
    string SignalHash(string userAgent, string ipAddress);
    string RiskLevel(string storedHash, string currentHash);
}
