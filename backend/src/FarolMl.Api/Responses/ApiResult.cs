using System.Text.Json.Serialization;

namespace FarolMl.Api.Responses;

public sealed record ApiError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message);

public sealed record ApiResult<T>(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("error")] ApiError? Error,
    [property: JsonPropertyName("correlationId")] string CorrelationId);

public static class ApiResult
{
    public static ApiResult<T> Ok<T>(T data, string correlationId) =>
        new(true, data, null, correlationId);

    public static ApiResult<object> Fail(
        string code, string message, string correlationId) =>
        new(false, null, new ApiError(code, message), correlationId);
}
