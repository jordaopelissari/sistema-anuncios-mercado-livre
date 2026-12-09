using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MpIa.Api.Api.Controllers;

/// <summary>Utilidades compartilhadas pelos controllers.</summary>
public static class ControllerUtil
{
    /// <summary>Os nomes dos campos presentes no JSON recebido (para
    /// distinguir "campo não enviado" de "campo enviado como null").</summary>
    public static HashSet<string> CamposPresentes(JsonElement corpo) =>
        corpo.ValueKind == JsonValueKind.Object
            ? corpo.EnumerateObject()
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

    public static string? Str(JsonElement corpo, string nome) =>
        corpo.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    public static bool? Bool(JsonElement corpo, string nome) =>
        corpo.TryGetProperty(nome, out var v)
            && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean() : null;

    public static int? Int(JsonElement corpo, string nome) =>
        corpo.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetInt32() : null;

    public static decimal? Dec(JsonElement corpo, string nome) =>
        corpo.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDecimal() : null;

    public static double? Double(JsonElement corpo, string nome) =>
        corpo.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;
}
