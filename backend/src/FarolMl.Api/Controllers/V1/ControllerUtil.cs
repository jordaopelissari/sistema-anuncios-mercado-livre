using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace FarolMl.Api.Controllers.V1;

public static class ControllerUtil
{

    public static bool IsPlatformAdmin(ClaimsPrincipal user) =>
        user.IsInRole("admin") || user.FindFirst("papel")?.Value == "admin";

    public static string Username(ClaimsPrincipal user) =>
        user.FindFirst("preferred_username")?.Value
        ?? user.Identity?.Name ?? "";

    public static ObjectResult PlatformAdminOnly(ControllerBase controller) =>
        controller.StatusCode(403, new
        {
            error = "Esta configuração é só do admin da plataforma.",
        });

    public static HashSet<string> PresentFields(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
            ? body.EnumerateObject()
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

    public static string Str(JsonElement body, string name) =>
        body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

    public static Guid Guid(JsonElement body, string name) =>
        System.Guid.TryParse(Str(body, name), out var value)
            ? value : System.Guid.Empty;

    public static Guid? NullableGuid(JsonElement body, string name) =>
        System.Guid.TryParse(Str(body, name), out var value)
            && value != System.Guid.Empty ? value : null;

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
