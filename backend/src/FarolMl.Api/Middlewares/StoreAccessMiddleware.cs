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
        var storeIds = await RequestedStoreIdsAsync(context);
        if (storeIds.Count == 0)
        {
            await next(context);
            return;
        }
        var claimStore = context.User.FindFirst("store_id")?.Value
            ?? context.User.FindFirst("loja")?.Value;
        HashSet<string> mine;
        if (!string.IsNullOrWhiteSpace(claimStore))
        {
            mine = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { claimStore.Trim() };
        }
        else
        {
            var username = context.User.FindFirst("preferred_username")?.Value
                ?? context.User.Identity?.Name ?? "";
            mine = (await companies.ListAsync(context.RequestAborted))
                .Where(c => c.Members.Contains(username))
                .Select(c => c.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        if (storeIds.All(mine.Contains))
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

    private static async Task<HashSet<string>> RequestedStoreIdsAsync(
        HttpContext context)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in context.Request.Query["store_id"])
            Add(ids, value);
        var segments = context.Request.Path.Value?
            .Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (segments.Length >= 4
            && segments[0] == "api"
            && segments[1] == "v1"
            && segments[2] == "companies")
            Add(ids, Uri.UnescapeDataString(segments[3]));
        if (HttpMethods.IsPost(context.Request.Method)
            || HttpMethods.IsPut(context.Request.Method)
            || HttpMethods.IsPatch(context.Request.Method))
            await AddBodyStoreIdsAsync(context, ids);
        return ids;
    }

    private static async Task AddBodyStoreIdsAsync(
        HttpContext context, HashSet<string> ids)
    {
        if (context.Request.ContentLength is null or 0) return;
        var contentType = context.Request.ContentType ?? "";
        if (!contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
            return;
        context.Request.EnableBuffering();
        try
        {
            using var document = await JsonDocument.ParseAsync(
                context.Request.Body,
                cancellationToken: context.RequestAborted);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return;
            foreach (var name in new[] { "store_id", "company_id" })
                if (document.RootElement.TryGetProperty(name, out var value)
                    && value.ValueKind == JsonValueKind.String)
                    Add(ids, value.GetString());
        }
        catch (JsonException)
        {
        }
        finally
        {
            context.Request.Body.Position = 0;
        }
    }

    private static void Add(HashSet<string> ids, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) ids.Add(value.Trim());
    }
}
