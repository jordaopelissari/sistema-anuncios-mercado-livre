namespace MpIa.Domain;

/// <summary>Business-rule error: becomes a 400 with the message, no stack trace.</summary>
public class AppException(string message) : Exception(message);
