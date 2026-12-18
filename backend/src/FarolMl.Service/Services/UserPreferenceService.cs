using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FarolMl.Domain;

using FarolMl.Domain.Interfaces;

using FarolMl.Service.ExternalServices.MercadoLivre;

namespace FarolMl.Service.Services;

public sealed class UserPreferenceService(IMercadoLivreRepository ml)
    : IUserPreferenceService
{
    public Task<string> GetAsync(
        string companyId, string username, string key,
        CancellationToken ct = default) =>
        ml.GetUserPreferenceAsync(companyId, username, key, ct);

    public Task SetAsync(
        string companyId, string username, string key, string value,
        CancellationToken ct = default) =>
        ml.SetUserPreferenceAsync(new UserPreferenceDto
        {
            CompanyId = companyId,
            Username = username,
            PreferenceKey = key,
            PreferenceValue = value,
            UpdatedAt = DateTime.UtcNow,
        }, ct);
}
