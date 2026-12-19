using System.Text.Json;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Middlewares;

public sealed class StoreAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ICompanyService companies)
    {
        if (context.User.Identity?.IsAuthenticated != true
            || IsPlatformAdmin(context)
            || !context.Request.Path.StartsWithSegments("/api/v1"))
        {
            await next(context);
            return;
        }
        var (storeIds, invalid) = await RequestedStoreIdsAsync(context);
        if (storeIds.Count == 0 && !invalid)
        {
            await next(context);
            return;
        }
        var claimStore = context.User.FindFirst("store_id")?.Value
            ?? context.User.FindFirst("loja")?.Value;
        HashSet<Guid> mine;
        if (Guid.TryParse(claimStore, out var claimId)
            && claimId != Guid.Empty)
        {
            mine = [claimId];
        }
        else
        {
            var username = context.User.FindFirst("preferred_username")?.Value
                ?? context.User.Identity?.Name ?? "";
            mine = (await companies.ListAsync(context.RequestAborted))
                .Where(c => c.Members.Contains(username))
                .Select(c => c.Id)
                .ToHashSet();
        }
        if (!invalid && storeIds.All(mine.Contains))
        {
            await next(context);
            return;
        }
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Você não tem acesso a esta loja.",
            code = "store_access_denied",
        });
    }

    private static bool IsPlatformAdmin(HttpContext context) =>
        context.User.IsInRole("admin")
        || context.User.FindFirst("papel")?.Value == "admin";

    private static async Task<(HashSet<Guid> Ids, bool Invalid)>
        RequestedStoreIdsAsync(HttpContext context)
    {
        var ids = new HashSet<Guid>();
        var invalid = false;
        foreach (var value in context.Request.Query["store_id"])
            invalid |= !Add(ids, value);
        var segments = context.Request.Path.Value?
            .Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (segments.Length >= 4
            && segments[0] == "api"
            && segments[1] == "v1"
            && segments[2] == "companies")
            invalid |= !Add(ids, Uri.UnescapeDataString(segments[3]));
        if (HttpMethods.IsPost(context.Request.Method)
            || HttpMethods.IsPut(context.Request.Method)
            || HttpMethods.IsPatch(context.Request.Method))
            invalid |= !await AddBodyStoreIdsAsync(context, ids);
        return (ids, invalid);
    }

    private static async Task<bool> AddBodyStoreIdsAsync(
        HttpContext context, HashSet<Guid> ids)
    {
        if (context.Request.ContentLength is null or 0) return true;
        var contentType = context.Request.ContentType ?? "";
        if (!contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
            return true;
        context.Request.EnableBuffering();
        try
        {
            using var document = await JsonDocument.ParseAsync(
                context.Request.Body,
                cancellationToken: context.RequestAborted);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return true;
            var valid = true;
            foreach (var name in new[] { "store_id", "company_id" })
                if (document.RootElement.TryGetProperty(name, out var value)
                    && value.ValueKind == JsonValueKind.String)
                    valid &= Add(ids, value.GetString());
            return valid;
        }
        catch (JsonException)
        {
            return true;
        }
        finally
        {
            context.Request.Body.Position = 0;
        }
    }

    private static bool Add(HashSet<Guid> ids, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Guid.TryParse(value.Trim(), out var id)
            || id == Guid.Empty)
            return false;
        ids.Add(id);
        return true;
    }
}
