using FarolMl.Domain;

namespace FarolMl.Api.Middlewares;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next, ILogger<ExceptionHandlingMiddleware> log)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (AppException ex)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            await http.Response.WriteAsJsonAsync(new { error = ex.Message });
        }
        catch (BadHttpRequestException ex)
        {
            log.LogWarning(
                "Requisição recusada em {Method} {Path}: {Status}",
                http.Request.Method, http.Request.Path, ex.StatusCode);
            http.Response.StatusCode = ex.StatusCode;
            await http.Response.WriteAsJsonAsync(new
            {
                error = ex.StatusCode ==
                        StatusCodes.Status413PayloadTooLarge
                    ? "O conteúdo enviado é maior que o permitido."
                    : "Requisição inválida.",
                code = ex.StatusCode ==
                        StatusCodes.Status413PayloadTooLarge
                    ? "payload_too_large"
                    : "invalid_request",
            });
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha não tratada em {Path}", http.Request.Path);
            http.Response.StatusCode =
                StatusCodes.Status500InternalServerError;
            await http.Response.WriteAsJsonAsync(new
            {
                error = "Algo deu errado ao processar a chamada.",
            });
        }
    }
}
