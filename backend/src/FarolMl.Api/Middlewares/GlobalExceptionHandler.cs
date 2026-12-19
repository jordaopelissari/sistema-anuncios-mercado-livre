using System.Text.Json;
using FarolMl.Api.Responses;
using FarolMl.Domain;
using Microsoft.AspNetCore.Diagnostics;

namespace FarolMl.Api.Middlewares;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> log) : IExceptionHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async ValueTask<bool> TryHandleAsync(
        HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException
            && http.RequestAborted.IsCancellationRequested)
            return true;
        if (http.Response.HasStarted) return false;
        var correlationId = ApiEnvelopeMiddleware.CorrelationId(http);
        var (status, code, message) = Map(exception);
        if (status >= 500)
            log.LogError(exception,
                "Falha não tratada. CorrelationId {CorrelationId} " +
                "{Method} {Path}",
                correlationId, http.Request.Method, http.Request.Path);
        else
            log.LogWarning(
                "Requisição recusada. CorrelationId {CorrelationId} " +
                "{Method} {Path} {Status} {Code}",
                correlationId, http.Request.Method, http.Request.Path,
                status, code);
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json; charset=utf-8";
        await http.Response.WriteAsJsonAsync(
            ApiResult.Fail(code, message, correlationId), JsonOptions, ct);
        return true;
    }

    private static (int Status, string Code, string Message) Map(
        Exception exception) => exception switch
    {
        AppException app => (app.StatusCode, app.Code, app.Message),
        BadHttpRequestException bad => MapBadRequest(bad.StatusCode),
        JsonException or FormatException or OverflowException =>
            (StatusCodes.Status400BadRequest, "invalid_request",
                "Dados inválidos. Confira as informações e tente de novo."),
        _ => (StatusCodes.Status500InternalServerError, "internal_error",
            "Algo deu errado ao processar a chamada."),
    };

    private static (int Status, string Code, string Message) MapBadRequest(
        int status) => status switch
    {
        StatusCodes.Status413PayloadTooLarge =>
            (status, "payload_too_large",
                "O conteúdo enviado é maior que o permitido."),
        StatusCodes.Status414UriTooLong =>
            (status, "uri_too_long",
                "O endereço enviado é maior que o permitido."),
        StatusCodes.Status431RequestHeaderFieldsTooLarge =>
            (status, "headers_too_large",
                "Os cabeçalhos enviados são maiores que o permitido."),
        StatusCodes.Status408RequestTimeout =>
            (status, "request_timeout",
                "A requisição demorou demais e foi encerrada."),
        _ => (StatusCodes.Status400BadRequest, "invalid_request",
            "Requisição inválida."),
    };
}
