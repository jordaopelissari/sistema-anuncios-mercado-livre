using System.Security.Claims;
using System.Text.Json;
using FarolMl.Domain;
using Microsoft.AspNetCore.Mvc;
using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Controllers.V1;

public static class ControllerUtil
{
    public static bool IsPlatformAdmin(ClaimsPrincipal user) =>
        user.IsInRole("admin") || user.FindFirst("papel")?.Value == "admin";

    public static IReadOnlyCollection<Guid>? AllowedStoreIds(
        ControllerBase controller) =>
        IsPlatformAdmin(controller.User)
            ? null
            : controller.HttpContext.Items.TryGetValue(
                    StoreAccessMiddleware.AllowedStoreIdsItem, out var value)
                && value is IReadOnlyCollection<Guid> ids
                ? ids
                : [];

    public static string Username(ClaimsPrincipal user) =>
        user.FindFirst("preferred_username")?.Value
        ?? user.Identity?.Name ?? "";

    public static ObjectResult PlatformAdminOnly(ControllerBase controller) =>
        controller.StatusCode(403, new
        {
            error = "Esta configuração é só do admin da plataforma.",
            code = "forbidden",
        });

    public static HashSet<string> PresentFields(JsonElement body)
    {
        EnsureObject(body);
        return body.EnumerateObject()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static string Str(
        JsonElement body, string name, int maxLength = 10000)
    {
        if (!TryField(body, name, out var value)) return "";
        if (value.ValueKind != JsonValueKind.String)
            throw InvalidField(name);
        var text = value.GetString() ?? "";
        if (text.Length > maxLength) throw InvalidField(name);
        return text;
    }

    public static Guid Guid(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return System.Guid.Empty;
        return GuidValue(value, name);
    }

    public static Guid? NullableGuid(JsonElement body, string name)
    {
        var value = Guid(body, name);
        return value == System.Guid.Empty ? null : value;
    }

    public static Guid GuidValue(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.String
            || !System.Guid.TryParse(value.GetString(), out var guid))
            throw InvalidField(name);
        return guid;
    }

    public static bool? Bool(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return null;
        if (value.ValueKind is not (JsonValueKind.True
                or JsonValueKind.False))
            throw InvalidField(name);
        return value.GetBoolean();
    }

    public static int? Int(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return null;
        return IntValue(value, name);
    }

    public static long? Long(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return null;
        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var number))
            throw InvalidField(name);
        return number;
    }

    public static decimal? Dec(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return null;
        return DecValue(value, name);
    }

    public static double? Double(JsonElement body, string name)
    {
        if (!TryField(body, name, out var value)) return null;
        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetDouble(out var number)
            || !double.IsFinite(number)
            || Math.Abs(number) > 1_000_000_000_000d)
            throw InvalidField(name);
        return number;
    }

    public static int IntValue(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number))
            throw InvalidField(name);
        return number;
    }

    public static decimal DecValue(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetDecimal(out var number)
            || Math.Abs(number) > 1_000_000_000_000m)
            throw InvalidField(name);
        return number;
    }

    public static JsonElement RequiredField(JsonElement body, string name)
    {
        EnsureObject(body);
        if (!body.TryGetProperty(name, out var value)
            || value.ValueKind is JsonValueKind.Null
                or JsonValueKind.Undefined)
            throw InvalidField(name);
        return value;
    }

    private static bool TryField(
        JsonElement body, string name, out JsonElement value)
    {
        EnsureObject(body);
        if (!body.TryGetProperty(name, out value)
            || value.ValueKind is JsonValueKind.Null
                or JsonValueKind.Undefined)
        {
            value = default;
            return false;
        }
        return true;
    }

    private static void EnsureObject(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object)
            throw new AppException(
                "Dados inválidos. Confira as informações e tente de novo.",
                "invalid_request");
    }

    private static AppException InvalidField(string name) =>
        new($"Campo '{name}' inválido.", "invalid_request");
}
