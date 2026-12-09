namespace MpIa.Service;

/// <summary>Erro de regra de negócio: vira 400 com a mensagem, sem stack.</summary>
public class AppException(string message) : Exception(message);
