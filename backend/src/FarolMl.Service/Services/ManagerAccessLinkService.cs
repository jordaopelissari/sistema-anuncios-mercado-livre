using System.Security.Cryptography;
using System.Text;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace FarolMl.Service.Services;

public sealed class ManagerAccessLinkService(
    ICompanyRepository companies,
    IUserRepository users,
    IManagerAccessLinkRepository links,
    ILogger<ManagerAccessLinkService> log) : IManagerAccessLinkService
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(10);

    public async Task<ManagerAccessLinkDto> CreateAsync(
        Guid companyId, string createdBy,
        CancellationToken ct = default)
    {
        var company = await companies.GetAsync(companyId, ct)
            ?? throw new AppException(
                "Loja não encontrada.", "not_found", 404);
        var username = company.SuperUserUsername.Trim().ToLowerInvariant();
        if (!company.Active)
            throw new AppException(
                "Esta conta está inativa. Reative a conta antes de gerar o link de acesso.");
        if (username.Length == 0 || company.SuperUserDisabled)
            throw new AppException(
                "Esta empresa ainda não tem super usuário liberado para acessar.");
        var permissions = await users.ListPermissionsAsync(companyId, ct);
        if (!permissions.Any(p => string.Equals(
                p.Username, username, StringComparison.OrdinalIgnoreCase)))
            throw new AppException(
                "O super usuário desta empresa ainda não tem vínculo liberado para acessar.");
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.Add(LinkLifetime);
        await links.CreateAsync(
            Guid.CreateVersion7(), companyId, username, Hash(token),
            createdBy.Trim(), now, expiresAt, ct);
        log.LogInformation(
            "Link de acesso do super usuário gerado para a empresa {CompanyId} por {CreatedBy}.",
            companyId, createdBy.Trim());
        return new ManagerAccessLinkDto(true, username, token, expiresAt);
    }

    public async Task<ManagerAccessSessionDto> ConsumeAsync(
        string token, CancellationToken ct = default)
    {
        var value = token.Trim();
        if (value.Length is < 32 or > 128)
            throw InvalidLink();
        var session = await links.ConsumeAsync(
            Hash(value), DateTimeOffset.UtcNow, ct);
        if (session is null)
            throw InvalidLink();
        log.LogInformation(
            "Link de acesso do super usuário usado na empresa {CompanyId}.",
            session.CompanyId);
        return session;
    }

    private static AppException InvalidLink() => new(
        "Este link de acesso não vale mais. Peça um novo link para o admin da plataforma.",
        "invalid_access_link", 401);

    private static string Hash(string token) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)))
            .ToLowerInvariant();

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
