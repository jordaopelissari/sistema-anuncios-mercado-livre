using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MpIa.Api.Api.Controllers;

/// <summary>Helpers shared by the controllers.</summary>
public static class ControllerUtil
{
    /// <summary>The platform admin (admin da plataforma) — the only
    /// role that sees backend/infra/platform configuration. A store
    /// user, even the store's super user, is NOT this.</summary>
    public static bool IsPlatformAdmin(ClaimsPrincipal user) =>
        user.IsInRole("admin") || user.FindFirst("papel")?.Value == "admin";

    /// <summary>The logged username (Keycloak preferred_username).</summary>
    public static string Username(ClaimsPrincipal user) =>
        user.FindFirst("preferred_username")?.Value
        ?? user.Identity?.Name ?? "";

    /// <summary>403 for platform-internal routes: hiding in the front
    /// is not enough, the backend refuses store users too.</summary>
    public static ObjectResult PlatformAdminOnly(ControllerBase controller) =>
        controller.StatusCode(403, new
        {
            error = "Esta configuração é só do admin da plataforma.",
        });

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
