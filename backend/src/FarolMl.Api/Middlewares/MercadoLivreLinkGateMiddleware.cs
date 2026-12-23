using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Middlewares;

public sealed class MercadoLivreLinkGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context, IMercadoLivreLinkGateService gate)
    {
        if (context.User.Identity?.IsAuthenticated != true
            || IsPlatformAdmin(context)
            || !context.Request.Path.StartsWithSegments("/api/v1")
            || IsAllowedWithoutLink(context.Request))
        {
            await next(context);
            return;
        }
        var companyId = CompanyId(context);
        var state = companyId is { } id
            ? await gate.GetGateAsync(id, context.RequestAborted)
            : null;
        if (state is { Passed: true })
        {
            await next(context);
            return;
        }
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new
        {
            error = state is { SyncRequired: true }
                ? "A sincronização inicial com o Mercado Livre ainda " +
                  "não terminou. Conclua a sincronização para usar o " +
                  "FarolML."
                : "Conecte a conta do Mercado Livre da loja para " +
                  "usar o FarolML.",
            code = state is { SyncRequired: true }
                ? "ml_sync_required"
                : "ml_link_required",
        });
    }

    private static bool IsPlatformAdmin(HttpContext context) =>
        context.User.IsInRole("admin")
        || context.User.FindFirst("papel")?.Value == "admin";

    private static Guid? CompanyId(HttpContext context)
    {
        var claim = context.User.FindFirst("store_id")?.Value
            ?? context.User.FindFirst("loja")?.Value;
        if (Guid.TryParse(claim, out var claimId)
            && claimId != Guid.Empty)
            return claimId;
        if (context.Items.TryGetValue(
                StoreAccessMiddleware.AllowedStoreIdsItem, out var value)
            && value is HashSet<Guid> allowed
            && allowed.Count == 1)
            return allowed.Single();
        return null;
    }

    private static bool IsAllowedWithoutLink(HttpRequest request)
    {
        var path = request.Path.Value ?? "";
        if (path.StartsWith(
                "/api/v1/ml/connection", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(
                "/api/v1/antiforgery", StringComparison.OrdinalIgnoreCase))
            return true;
        if (HttpMethods.IsGet(request.Method)
            && (path.Equals("/api/v1/auth/session",
                    StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/me",
                    StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/step-up",
                    StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/health",
                    StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/companies",
                    StringComparison.OrdinalIgnoreCase)))
            return true;
        return HttpMethods.IsPost(request.Method)
            && (path.Equals("/api/v1/auth/logout",
                    StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/sessions/revoke",
                    StringComparison.OrdinalIgnoreCase));
    }
}
