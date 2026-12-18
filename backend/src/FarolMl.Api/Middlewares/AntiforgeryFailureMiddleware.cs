using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace FarolMl.Api.Middlewares;

public sealed class AntiforgeryFailureMiddleware(
    RequestDelegate next, ILogger<AntiforgeryFailureMiddleware> log)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var isWrite = !HttpMethods.IsGet(http.Request.Method)
            && !HttpMethods.IsHead(http.Request.Method)
            && !HttpMethods.IsOptions(http.Request.Method)
            && !HttpMethods.IsTrace(http.Request.Method);
        var endpoint = http.GetEndpoint();
        var ignored = endpoint?.Metadata
            .GetMetadata<IgnoreAntiforgeryTokenAttribute>() is not null;
        if (isWrite && !ignored && endpoint is not null)
        {
            try
            {
                await http.RequestServices
                    .GetRequiredService<IAntiforgery>()
                    .ValidateRequestAsync(http);
            }
            catch (AntiforgeryValidationException ex)
            {
                log.LogWarning(
                    "Antiforgery recusado em {Method} {Path}: {Reason}",
                    http.Request.Method, http.Request.Path, ex.Message);
                http.Response.StatusCode = StatusCodes.Status400BadRequest;
                await http.Response.WriteAsJsonAsync(new
                {
                    error = "Token de segurança expirado ou inválido. " +
                            "Atualize a página e tente de novo.",
                    code = "antiforgery_failed",
                });
                return;
            }
        }
        await next(http);
    }
}
