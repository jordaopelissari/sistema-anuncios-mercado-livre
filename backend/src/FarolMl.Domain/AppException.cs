namespace FarolMl.Domain;

public class AppException(
    string message,
    string code = "validation_error",
    int statusCode = 400) : Exception(message)
{
    public string Code { get; } = code;

    public int StatusCode { get; } = statusCode;
}
