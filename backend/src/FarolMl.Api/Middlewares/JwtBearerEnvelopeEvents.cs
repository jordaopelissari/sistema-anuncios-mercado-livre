using System.Text.Json;
using FarolMl.Api.Responses;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace FarolMl.Api.Middlewares;

public static class JwtBearerEnvelopeEvents
{
    public static JwtBearerEvents Create() => new()
    {
        OnChallenge = async context =>
        {
            context.HandleResponse();
            await WriteAsync(context.HttpContext,
                StatusCodes.Status401Unauthorized, "unauthorized",
                "Faça login para continuar.");
        },
        OnForbidden = async context =>
        {
            await WriteAsync(context.HttpContext,
                StatusCodes.Status403Forbidden, "forbidden",
                "Você não tem acesso a esta função.");
        },
    };

    private static async Task WriteAsync(
        HttpContext http, int status, string code, string message)
    {
        if (http.Response.HasStarted) return;
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json; charset=utf-8";
        await http.Response.WriteAsJsonAsync(ApiResult.Fail(
            code, message, ApiEnvelopeMiddleware.CorrelationId(http)));
    }
}
