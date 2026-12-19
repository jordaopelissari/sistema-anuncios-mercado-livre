using System.Globalization;
using System.Text;
using System.Text.Json;
using FarolMl.Api.Responses;

namespace FarolMl.Api.Middlewares;

public sealed class ApiEnvelopeMiddleware(
    RequestDelegate next,
    ILogger<ApiEnvelopeMiddleware> log,
    EndpointDataSource endpoints)
{
    private const string CorrelationItem = "CorrelationId";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static string CorrelationId(HttpContext http) =>
        http.Items.TryGetValue(CorrelationItem, out var value)
            && value is string id
            ? id
            : string.Empty;

    public async Task InvokeAsync(HttpContext http)
    {
        var correlationId = ResolveCorrelationId(http);
        http.TraceIdentifier = correlationId;
        http.Items[CorrelationItem] = correlationId;
        Sentry.SentrySdk.ConfigureScope(scope =>
        {
            scope.SetTag("correlation_id", correlationId);
            scope.SetExtra("correlation_id", correlationId);
        });
        http.Response.Headers["X-Correlation-Id"] = correlationId;
        using var scope = log.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["Method"] = http.Request.Method,
            ["Path"] = http.Request.Path.Value ?? string.Empty,
        });
        if (!ShouldWrap(http.Request.Path))
        {
            await next(http);
            return;
        }
        if (await TryRejectUnmatchedRouteAsync(http, correlationId))
            return;
        var originalBody = http.Response.Body;
        using var buffer = new MemoryStream();
        http.Response.Body = buffer;
        try
        {
            await next(http);
        }
        finally
        {
            http.Response.Body = originalBody;
        }
        http.Response.Headers["X-Correlation-Id"] = correlationId;
        await WriteWrappedAsync(http, buffer, correlationId);
    }

    private static bool ShouldWrap(PathString path) =>
        path.StartsWithSegments("/api")
        || path.StartsWithSegments("/health")
        || path.StartsWithSegments("/antiforgery")
        || path == "/";

    private static string ResolveCorrelationId(HttpContext http)
    {
        var incoming = http.Request.Headers["X-Correlation-Id"]
            .ToString().Trim();
        return Guid.TryParse(incoming, out var parsed)
            ? parsed.ToString()
            : Guid.CreateVersion7().ToString();
    }

    private async Task<bool> TryRejectUnmatchedRouteAsync(
        HttpContext http, string correlationId)
    {
        if (http.GetEndpoint() is not null
            || HttpMethods.IsOptions(http.Request.Method)
            || (!http.Request.Path.StartsWithSegments("/api")
                && !http.Request.Path.StartsWithSegments("/health"))
            || http.Request.Path == "/api/v1/auth/callback"
            || http.Request.Path == "/api/v1/auth/signed-out")
            return false;
        var allowed = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in endpoints.Endpoints
                     .OfType<RouteEndpoint>())
        {
            if (!PathMatches(endpoint, http.Request.Path))
                continue;
            var methods = endpoint.Metadata
                .GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            if (methods is null) return false;
            foreach (var method in methods) allowed.Add(method);
        }
        if (allowed.Count > 0 && !allowed.Contains(http.Request.Method))
        {
            http.Response.Headers.Allow = string.Join(", ", allowed);
            await WriteErrorAsync(http, StatusCodes.Status405MethodNotAllowed,
                "method_not_allowed",
                "Método não permitido para este endereço.", correlationId);
            return true;
        }
        if (allowed.Count == 0)
        {
            await WriteErrorAsync(http, StatusCodes.Status404NotFound,
                "not_found", "Endereço não encontrado.", correlationId);
            return true;
        }
        return false;
    }

    private static bool PathMatches(RouteEndpoint endpoint, PathString path)
    {
        var pattern = endpoint.RoutePattern.RawText ?? string.Empty;
        var patternSegments = pattern.Split('/',
            StringSplitOptions.RemoveEmptyEntries);
        var pathSegments = (path.Value ?? string.Empty).Split('/',
            StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < patternSegments.Length; i++)
        {
            var segment = patternSegments[i];
            if (segment.StartsWith("{**", StringComparison.Ordinal))
                return true;
            if (i >= pathSegments.Length)
                return segment.EndsWith("?}", StringComparison.Ordinal);
            if (!segment.StartsWith('{'))
            {
                if (!string.Equals(segment, pathSegments[i],
                        StringComparison.OrdinalIgnoreCase))
                    return false;
                continue;
            }
            if (!ConstraintMatches(segment, pathSegments[i]))
                return false;
        }
        return patternSegments.Length == pathSegments.Length;
    }

    private static bool ConstraintMatches(string segment, string value)
    {
        var inner = segment.Trim('{', '}').TrimEnd('?');
        var parts = inner.Split(':');
        if (parts.Length < 2) return value.Length > 0;
        var decoded = Uri.UnescapeDataString(value);
        return parts[1] switch
        {
            "int" => int.TryParse(decoded, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out _),
            "long" => long.TryParse(decoded, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out _),
            "guid" => Guid.TryParse(decoded, out _),
            "datetime" => DateTime.TryParse(decoded,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out _),
            "bool" => bool.TryParse(decoded, out _),
            "decimal" => decimal.TryParse(decoded, NumberStyles.Number,
                CultureInfo.InvariantCulture, out _),
            "double" or "float" => double.TryParse(decoded,
                NumberStyles.Float, CultureInfo.InvariantCulture, out _),
            _ => value.Length > 0,
        };
    }

    private static async Task WriteWrappedAsync(
        HttpContext http, MemoryStream buffer, string correlationId)
    {
        var status = http.Response.StatusCode;
        var contentType = http.Response.ContentType ?? string.Empty;
        var isJson = contentType.Contains("json",
            StringComparison.OrdinalIgnoreCase);
        if (status is >= 300 and < 400
            || status == StatusCodes.Status204NoContent
            || status == StatusCodes.Status304NotModified
            || (!isJson && buffer.Length > 0))
        {
            buffer.Position = 0;
            http.Response.ContentLength = buffer.Length;
            await buffer.CopyToAsync(http.Response.Body,
                http.RequestAborted);
            return;
        }
        JsonElement? payload = null;
        if (buffer.Length > 0)
        {
            try
            {
                using var document = JsonDocument.Parse(
                    Encoding.UTF8.GetString(buffer.ToArray()));
                payload = document.RootElement.Clone();
            }
            catch (JsonException)
            {
                payload = null;
            }
        }
        if (payload is { ValueKind: JsonValueKind.Object } existing
            && existing.TryGetProperty("success", out _)
            && existing.TryGetProperty("correlationId", out _))
        {
            buffer.Position = 0;
            http.Response.ContentLength = buffer.Length;
            await buffer.CopyToAsync(http.Response.Body,
                http.RequestAborted);
            return;
        }
        object result;
        if (status is >= 200 and < 300)
        {
            result = ApiResult.Ok(payload, correlationId);
        }
        else
        {
            var (code, message) = ErrorFrom(status, payload);
            result = ApiResult.Fail(code, message, correlationId);
        }
        await WriteJsonAsync(http, result);
    }

    private static (string Code, string Message) ErrorFrom(
        int status, JsonElement? payload)
    {
        if (payload is { ValueKind: JsonValueKind.Object } body)
        {
            var code = Text(body, "code");
            var message = Text(body, "message");
            if (message.Length == 0) message = Text(body, "error");
            if (message.Length > 0)
                return (code.Length > 0 ? code : DefaultCode(status),
                    message);
        }
        return (DefaultCode(status), DefaultMessage(status));
    }

    private static string Text(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static string DefaultCode(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "invalid_request",
        StatusCodes.Status401Unauthorized => "unauthorized",
        StatusCodes.Status403Forbidden => "forbidden",
        StatusCodes.Status404NotFound => "not_found",
        StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
        StatusCodes.Status409Conflict => "conflict",
        StatusCodes.Status410Gone => "gone",
        StatusCodes.Status413PayloadTooLarge => "payload_too_large",
        StatusCodes.Status415UnsupportedMediaType =>
            "unsupported_media_type",
        StatusCodes.Status429TooManyRequests => "rate_limited",
        _ => "internal_error",
    };

    private static string DefaultMessage(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Requisição inválida.",
        StatusCodes.Status401Unauthorized =>
            "Faça login para continuar.",
        StatusCodes.Status403Forbidden =>
            "Você não tem acesso a esta função.",
        StatusCodes.Status404NotFound => "Endereço não encontrado.",
        StatusCodes.Status405MethodNotAllowed =>
            "Método não permitido para este endereço.",
        StatusCodes.Status409Conflict =>
            "A operação entrou em conflito com o estado atual.",
        StatusCodes.Status410Gone => "Este endereço não está mais ativo.",
        StatusCodes.Status413PayloadTooLarge =>
            "O conteúdo enviado é maior que o permitido.",
        StatusCodes.Status415UnsupportedMediaType =>
            "Formato de conteúdo não suportado.",
        StatusCodes.Status429TooManyRequests =>
            "Muitas requisições em pouco tempo. " +
            "Aguarde um pouco e tente de novo.",
        _ => "Algo deu errado ao processar a chamada.",
    };

    private static async Task WriteErrorAsync(
        HttpContext http, int status, string code, string message,
        string correlationId)
    {
        http.Response.StatusCode = status;
        await WriteJsonAsync(http,
            ApiResult.Fail(code, message, correlationId));
    }

    private static async Task WriteJsonAsync(HttpContext http, object result)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(result, JsonOptions);
        http.Response.ContentType = "application/json; charset=utf-8";
        http.Response.ContentLength = bytes.Length;
        await http.Response.Body.WriteAsync(bytes, http.RequestAborted);
    }
}
