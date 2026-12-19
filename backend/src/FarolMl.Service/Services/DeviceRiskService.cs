using System.Net;
using System.Security.Cryptography;
using System.Text;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Service.Services;

public sealed class DeviceRiskService : IDeviceRiskService
{
    public string SignalHash(string userAgent, string ipAddress)
    {
        var signal = string.Join('|',
            BrowserFamily(userAgent),
            OperatingSystemFamily(userAgent),
            DeviceClass(userAgent),
            NetworkPrefix(ipAddress));
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(signal)))
            .ToLowerInvariant();
    }

    public string RiskLevel(string storedHash, string currentHash) =>
        storedHash.Length == 0 || storedHash == currentHash
            ? "normal"
            : "elevated";

    private static string BrowserFamily(string userAgent) =>
        userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase)
            ? "edge"
            : userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase)
                ? "firefox"
                : userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)
                    ? "chrome"
                    : userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase)
                        ? "safari"
                        : "other";

    private static string OperatingSystemFamily(string userAgent) =>
        userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase)
            ? "windows"
            : userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)
                ? "android"
                : userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
                    || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)
                    ? "ios"
                    : userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase)
                        ? "macos"
                        : userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase)
                            ? "linux"
                            : "other";

    private static string DeviceClass(string userAgent) =>
        userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            ? "mobile"
            : "desktop";

    private static string NetworkPrefix(string ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var address))
            return "unknown";
        var bytes = address.GetAddressBytes();
        if (bytes.Length == 4)
            return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.0/24";
        var groups = new string[3];
        for (var i = 0; i < groups.Length; i++)
            groups[i] = ((bytes[i * 2] << 8) | bytes[i * 2 + 1])
                .ToString("x");
        return string.Join(':', groups) + "::/48";
    }
}
