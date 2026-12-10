using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MpIa.Api.Api.Controllers;

/// <summary>Helpers shared by the controllers.</summary>
public static class ControllerUtil
{
    /// <summary>The names of the fields present in the received JSON (to
    /// distinguish "field not sent" from "field sent as null").</summary>
    public static HashSet<string> PresentFields(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
            ? body.EnumerateObject()
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

    /// <summary>String field of the JSON body, or "" when absent/not a string.</summary>
    public static string Str(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

    public static bool? Bool(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v)
            && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean() : null;

    public static int? Int(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetInt32() : null;

    public static decimal? Dec(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDecimal() : null;

    public static double? Double(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;
}
