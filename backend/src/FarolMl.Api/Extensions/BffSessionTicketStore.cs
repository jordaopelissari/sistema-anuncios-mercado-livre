using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Extensions;

public sealed class BffSessionTicketStore(IDistributedCache cache)
    : ITicketStore, IBffSessionStore
{
    private static readonly SemaphoreSlim IndexLock = new(1, 1);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        await SaveAsync(key, ticket);
        await IndexAsync(key, ticket);
        return key;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        await SaveAsync(key, ticket);
        await IndexAsync(key, ticket);
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var bytes = await cache.GetAsync(TicketKey(key));
        if (bytes is null) return null;
        try
        {
            return TicketSerializer.Default.Deserialize(bytes);
        }
        catch (Exception ex) when (
            ex is InvalidOperationException or FormatException)
        {
            await cache.RemoveAsync(TicketKey(key));
            return null;
        }
    }

    public async Task RemoveAsync(string key)
    {
        var ticket = await RetrieveAsync(key);
        await cache.RemoveAsync(TicketKey(key));
        if (ticket is null) return;
        await TombstoneAsync(Hash(key), ticket, "revoked");
        await UnindexAsync(key, ticket);
    }

    public async Task<SessionReuseDto?> CheckReuseAsync(
        string sessionKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sessionKey)) return null;
        var raw = await cache.GetStringAsync(
            TombstoneKey(Hash(sessionKey)), ct);
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try
        {
            return JsonSerializer.Deserialize<SessionReuseDto>(raw);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<int> RevokeUserSessionsAsync(
        string username, CancellationToken ct = default)
    {
        var indexKey = UserIndexKey(username);
        var keys = await ReadIndexAsync(indexKey, ct);
        foreach (var hashed in keys)
        {
            var ticket = await RetrieveByHashAsync(hashed, ct);
            await cache.RemoveAsync("bff:session:" + hashed, ct);
            if (ticket is not null)
                await TombstoneAsync(hashed, ticket, "revoked");
            var sid = ticket?.Principal.FindFirst("sid")?.Value ?? "";
            if (sid.Length > 0)
                await cache.RemoveAsync(SidIndexKey(sid), ct);
        }
        await cache.RemoveAsync(indexKey, ct);
        return keys.Count;
    }

    public async Task<bool> RevokeSessionByIdAsync(
        string sessionId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return false;
        var hashed = await cache.GetStringAsync(
            SidIndexKey(sessionId), ct);
        if (string.IsNullOrWhiteSpace(hashed)) return false;
        var ticket = await RetrieveByHashAsync(hashed, ct);
        await cache.RemoveAsync("bff:session:" + hashed, ct);
        if (ticket is not null)
            await TombstoneAsync(hashed, ticket, "revoked");
        await cache.RemoveAsync(SidIndexKey(sessionId), ct);
        var username = Username(ticket);
        if (username.Length > 0)
            await RemoveFromUserIndexAsync(username, hashed, ct);
        return true;
    }

    private async Task TombstoneAsync(
        string hashed, AuthenticationTicket ticket, string kind)
    {
        var reuse = new SessionReuseDto(
            Username(ticket),
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            kind);
        await cache.SetStringAsync(TombstoneKey(hashed),
            JsonSerializer.Serialize(reuse),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = SessionLifetime,
            });
    }

    private async Task SaveAsync(string key, AuthenticationTicket ticket)
    {
        var bytes = TicketSerializer.Default.Serialize(ticket);
        var expires = ticket.Properties.ExpiresUtc;
        var lifetime = expires is not null
            && expires.Value > DateTimeOffset.UtcNow
            ? expires.Value - DateTimeOffset.UtcNow
            : SessionLifetime;
        if (lifetime > SessionLifetime) lifetime = SessionLifetime;
        await cache.SetAsync(TicketKey(key), bytes,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = lifetime,
            });
    }

    private async Task IndexAsync(string key, AuthenticationTicket ticket)
    {
        var hashed = Hash(key);
        var username = Username(ticket);
        var sid = ticket.Principal.FindFirst("sid")?.Value ?? "";
        await IndexLock.WaitAsync();
        try
        {
            if (username.Length > 0)
            {
                var indexKey = UserIndexKey(username);
                var keys = await ReadIndexAsync(indexKey, default);
                if (!keys.Contains(hashed)) keys.Add(hashed);
                await cache.SetStringAsync(indexKey,
                    JsonSerializer.Serialize(keys),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = SessionLifetime,
                    });
            }
            if (sid.Length > 0)
                await cache.SetStringAsync(SidIndexKey(sid), hashed,
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = SessionLifetime,
                    });
        }
        finally
        {
            IndexLock.Release();
        }
    }

    private async Task UnindexAsync(string key, AuthenticationTicket ticket)
    {
        var hashed = Hash(key);
        var username = Username(ticket);
        var sid = ticket.Principal.FindFirst("sid")?.Value ?? "";
        if (sid.Length > 0)
            await cache.RemoveAsync(SidIndexKey(sid));
        if (username.Length > 0)
            await RemoveFromUserIndexAsync(username, hashed, default);
    }

    private async Task RemoveFromUserIndexAsync(
        string username, string hashed, CancellationToken ct)
    {
        await IndexLock.WaitAsync(ct);
        try
        {
            var indexKey = UserIndexKey(username);
            var keys = await ReadIndexAsync(indexKey, ct);
            keys.Remove(hashed);
            if (keys.Count == 0)
                await cache.RemoveAsync(indexKey, ct);
            else
                await cache.SetStringAsync(indexKey,
                    JsonSerializer.Serialize(keys),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = SessionLifetime,
                    }, ct);
        }
        finally
        {
            IndexLock.Release();
        }
    }

    private async Task<AuthenticationTicket?> RetrieveByHashAsync(
        string hashed, CancellationToken ct)
    {
        var bytes = await cache.GetAsync("bff:session:" + hashed, ct);
        if (bytes is null) return null;
        try
        {
            return TicketSerializer.Default.Deserialize(bytes);
        }
        catch (Exception ex) when (
            ex is InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private async Task<List<string>> ReadIndexAsync(
        string indexKey, CancellationToken ct)
    {
        var raw = await cache.GetStringAsync(indexKey, ct);
        if (string.IsNullOrWhiteSpace(raw)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(raw) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string Username(AuthenticationTicket? ticket) =>
        ticket?.Principal.FindFirst("preferred_username")?.Value
        ?? ticket?.Principal.Identity?.Name
        ?? "";

    private static string TombstoneKey(string hashed) =>
        "bff:tombstone:" + hashed;

    private static string TicketKey(string key) =>
        "bff:session:" + Hash(key);

    private static string UserIndexKey(string username) =>
        "bff:user-sessions:" + username.Trim().ToLowerInvariant();

    private static string SidIndexKey(string sid) =>
        "bff:sid-session:" + sid;

    private static string Hash(string key) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(key)))
            .ToLowerInvariant();
}
