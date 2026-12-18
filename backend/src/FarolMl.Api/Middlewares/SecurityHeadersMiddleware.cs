namespace FarolMl.Api.Middlewares;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var headers = http.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-site";
        headers["Permissions-Policy"] =
            "camera=(), microphone=(), geolocation=(), payment=()";
        if (!http.Request.Path.StartsWithSegments("/swagger"))
            headers["Content-Security-Policy"] =
                "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";
        if (http.Request.IsHttps)
            headers["Strict-Transport-Security"] =
                "max-age=31536000; includeSubDomains";
        if (http.Request.Path.StartsWithSegments("/api")
            && !http.Request.Path.StartsWithSegments("/api/v1/files"))
            headers["Cache-Control"] = "no-store";
        await next(http);
    }
}
