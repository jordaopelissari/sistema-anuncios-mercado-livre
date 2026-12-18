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
