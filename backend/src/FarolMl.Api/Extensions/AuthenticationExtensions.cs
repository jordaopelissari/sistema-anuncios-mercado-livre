using System.Collections.Concurrent;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using FarolMl.Api.Middlewares;
using FarolMl.Api.Responses;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Extensions;

public static class AuthenticationExtensions
{
    public const string CookieScheme = "FarolMlSession";
    public const string OpenIdConnectScheme = "Keycloak";
    public const string PolicyScheme = "Bearer";
    public const string KeycloakBearerScheme = "BearerKc";
    public const string DevBearerScheme = "BearerDev";
    public const string CreatedAtItem = "bff.created_at";
    public const string LastActivityItem = "bff.last_activity_at";
    public const string DeviceSignalItem = "bff.device_signal";
    public const string RotatedAtItem = "bff.rotated_at";
    public const string AccessLinkItem = "bff.access_link";
    public static readonly TimeSpan AccessLinkSessionLifetime =
        TimeSpan.FromHours(1);
    public static readonly TimeSpan AccessLinkStepUpWindow =
        TimeSpan.FromMinutes(30);

    private static readonly ConcurrentDictionary<string, SemaphoreSlim>
        RefreshLocks = new();
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);

    public static string CookieName(IConfiguration config) =>
        CookieSecure(config) == CookieSecurePolicy.Always
            ? "__Host-farolml-session"
            : "farolml-session";

    public static CookieSecurePolicy CookieSecure(IConfiguration config) =>
        Enum.TryParse<CookieSecurePolicy>(
            config["Auth:Bff:CookieSecurePolicy"], true, out var policy)
            ? policy
            : CookieSecurePolicy.SameAsRequest;

    public static IServiceCollection AddFarolMlAuthentication(
        this IServiceCollection services, IConfiguration config,
        IWebHostEnvironment environment)
    {
        var authority = (config["Auth:Bff:Authority"]
            ?? config["Auth:Keycloak:Authority"]
            ?? "http://localhost:8080/realms/MP-IA").TrimEnd('/');
        var publicAuthority = (config["Auth:Bff:PublicAuthority"]
            ?? authority).TrimEnd('/');
        var audience = config["Auth:Keycloak:Audience"] ?? "mpia-api";
        var clientId = config["Auth:Bff:ClientId"] ?? "mpia-bff";
        var legacyEnabled = environment.IsDevelopment()
            && config.GetValue("Auth:LegacyLogin:Enabled", false)
            && !string.IsNullOrWhiteSpace(config["Auth:DevSigningKey"]);
        var requireHttpsMetadata = !environment.IsDevelopment();

        services.AddSingleton<BffSessionTicketStore>();
        services.AddSingleton<IBffSessionStore>(
            sp => sp.GetRequiredService<BffSessionTicketStore>());

        var authentication = services.AddAuthentication(PolicyScheme)
            .AddPolicyScheme(PolicyScheme, PolicyScheme, o =>
            {
                o.ForwardDefaultSelector = http =>
                {
                    var header = http.Request.Headers.Authorization
                        .ToString();
                    if (!header.StartsWith(
                            "Bearer ", StringComparison.OrdinalIgnoreCase))
                        return CookieScheme;
                    if (!legacyEnabled) return KeycloakBearerScheme;
                    var token = header[7..].Trim();
                    try
                    {
                        var jwt = new JwtSecurityTokenHandler()
                            .ReadJwtToken(token);
                        return jwt.Issuer == "mpia-dev"
                            ? DevBearerScheme
                            : KeycloakBearerScheme;
                    }
                    catch
                    {
                        return KeycloakBearerScheme;
                    }
                };
            })
            .AddCookie(CookieScheme, o =>
            {
                o.Cookie.Name = CookieName(config);
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecure(config);
                o.Cookie.Path = "/";
                o.Cookie.IsEssential = true;
                o.ExpireTimeSpan = SessionLifetime;
                o.SlidingExpiration = true;
                o.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = context =>
                        ValidateSessionAsync(context, config),
                    OnRedirectToLogin = context =>
                        WriteEnvelopeAsync(context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "unauthorized", "Faça login para continuar."),
                    OnRedirectToAccessDenied = context =>
                        WriteEnvelopeAsync(context.HttpContext,
                            StatusCodes.Status403Forbidden,
                            "forbidden",
                            "Você não tem acesso a esta função."),
                };
            })
            .AddJwtBearer(KeycloakBearerScheme, o =>
            {
                o.Authority = authority;
                o.Audience = audience;
                o.RequireHttpsMetadata = requireHttpsMetadata;
                o.MapInboundClaims = false;
                o.Events = JwtBearerEnvelopeEvents.Create();
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = IssuerVariants(authority, publicAuthority),
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                };
            })
            .AddOpenIdConnect(OpenIdConnectScheme, o =>
            {
                o.SignInScheme = CookieScheme;
                o.Authority = authority;
                o.ClientId = clientId;
                o.ClientSecret = config["Auth:Bff:ClientSecret"]
                    ?? string.Empty;
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.UsePkce = true;
                o.SaveTokens = true;
                o.GetClaimsFromUserInfoEndpoint = false;
                o.MapInboundClaims = false;
                o.RequireHttpsMetadata = requireHttpsMetadata;
                o.CallbackPath = "/api/v1/auth/callback";
                o.SignedOutCallbackPath = "/api/v1/auth/signed-out";
                o.Scope.Clear();
                o.Scope.Add("openid");
                o.Scope.Add("email");
                o.Scope.Add("profile");
                o.CorrelationCookie.SameSite = SameSiteMode.Lax;
                o.CorrelationCookie.SecurePolicy = CookieSecure(config);
                o.CorrelationCookie.HttpOnly = true;
                o.NonceCookie.SameSite = SameSiteMode.Lax;
                o.NonceCookie.SecurePolicy = CookieSecure(config);
                o.NonceCookie.HttpOnly = true;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = IssuerVariants(authority, publicAuthority),
                    ValidateAudience = true,
                    ValidAudience = clientId,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                };
                o.Events = new OpenIdConnectEvents
                {
                    OnRedirectToIdentityProvider = context =>
                    {
                        context.ProtocolMessage.IssuerAddress =
                            RewriteAuthority(
                                context.ProtocolMessage.IssuerAddress,
                                authority, publicAuthority);
                        AddLoginParameters(context);
                        return Task.CompletedTask;
                    },
                    OnRedirectToIdentityProviderForSignOut = context =>
                    {
                        context.ProtocolMessage.IssuerAddress =
                            RewriteAuthority(
                                context.ProtocolMessage.IssuerAddress,
                                authority, publicAuthority);
                        return Task.CompletedTask;
                    },
                    OnTicketReceived = async context =>
                    {
                        var properties = context.Properties
                            ?? new AuthenticationProperties();
                        context.Properties = properties;
                        EnrichClaims(context.Principal,
                            properties.GetTokenValue("access_token") ?? "");
                        var now = DateTimeOffset.UtcNow
                            .ToUnixTimeSeconds().ToString(
                                CultureInfo.InvariantCulture);
                        properties.Items[CreatedAtItem] = now;
                        properties.Items[LastActivityItem] = now;
                        properties.Items[DeviceSignalItem] =
                            DeviceSignal(context.HttpContext, config);
                        properties.Items[RotatedAtItem] = now;
                        var oldKey = BffSessionKeyResolver.Resolve(
                            context.HttpContext, config);
                        if (oldKey.Length > 0
                            && context.Principal is not null)
                        {
                            var store = context.HttpContext.RequestServices
                                .GetRequiredService<BffSessionTicketStore>();
                            await store.RenewAsync(oldKey,
                                AliasTicket(context.Principal, properties));
                        }
                        properties.IsPersistent = true;
                        properties.ExpiresUtc =
                            DateTimeOffset.UtcNow.Add(SessionLifetime);
                    },
                    OnRemoteFailure = context =>
                    {
                        context.HandleResponse();
                        context.Response.Redirect(
                            FrontendUrl(config) + "?login_error=1");
                        return Task.CompletedTask;
                    },
                };
            });

        if (legacyEnabled)
        {
            authentication.AddJwtBearer(DevBearerScheme, o =>
            {
                o.Events = JwtBearerEnvelopeEvents.Create();
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = "mpia-dev",
                    ValidateAudience = true,
                    ValidAudience = "mpia-front",
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(
                            config["Auth:DevSigningKey"]!)),
                };
            });
        }

        services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<BffSessionTicketStore>((options, store) =>
                options.SessionStore = store);
        services.AddScoped<IClaimsTransformation,
            KeycloakClaimsTransformation>();
        services.AddAuthorization(o =>
        {
            var requireAuthentication = config.GetValue(
                "Auth:RequireAuthentication", true);
            o.FallbackPolicy = requireAuthentication
                ? new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser().Build()
                : null;
        });
        return services;
    }

    public static async Task SignInAccessLinkAsync(
        HttpContext http, IConfiguration config,
        ManagerAccessSessionDto session)
    {
        var now = DateTimeOffset.UtcNow;
        var nowSeconds = now.ToUnixTimeSeconds().ToString(
            CultureInfo.InvariantCulture);
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, session.Username),
            new Claim("preferred_username", session.Username),
            new Claim("email", session.Email),
            new Claim("papel", "comum"),
            new Claim("store_id", session.CompanyId.ToString()),
            new Claim("auth_time", nowSeconds),
            new Claim("access_link", "true"),
            new Claim("access_link_issued_at", nowSeconds),
        ], CookieScheme, "preferred_username", ClaimTypes.Role);
        var properties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = now.Add(AccessLinkSessionLifetime),
        };
        properties.Items[CreatedAtItem] = nowSeconds;
        properties.Items[LastActivityItem] = nowSeconds;
        properties.Items[DeviceSignalItem] = DeviceSignal(http, config);
        properties.Items[RotatedAtItem] = nowSeconds;
        properties.Items[AccessLinkItem] = "true";
        await http.SignInAsync(
            CookieScheme, new ClaimsPrincipal(identity), properties);
    }

    public static string FrontendUrl(IConfiguration config) =>
        (config["Auth:Bff:FrontendUrl"]
            ?? config["MercadoLivre:FrontendReturnUrl"]
            ?? "http://localhost:5173/").TrimEnd('/') + "/";

    private static async Task ValidateSessionAsync(
        CookieValidatePrincipalContext context, IConfiguration config)
    {
        var now = DateTimeOffset.UtcNow;
        var created = ItemTime(context.Properties, CreatedAtItem) ?? now;
        var lastActivity =
            ItemTime(context.Properties, LastActivityItem) ?? created;
        var accessLink = context.Properties.Items.TryGetValue(
                AccessLinkItem, out var accessLinkValue)
            && accessLinkValue == "true";
        var sessionLifetime = accessLink
            ? AccessLinkSessionLifetime
            : SessionLifetime;
        if (now - created > sessionLifetime
            || now - lastActivity > IdleTimeout)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieScheme);
            return;
        }
        var expiresAt = context.Properties.GetTokenValue("expires_at");
        var accessExpires = DateTimeOffset.TryParse(
            expiresAt, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : DateTimeOffset.MinValue;
        if (!accessLink && accessExpires <= now.AddSeconds(60))
        {
            var refreshed = await RefreshSessionAsync(context, config);
            if (!refreshed)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieScheme);
                return;
            }
        }
        ApplyDeviceRisk(context, config);
        if (now - lastActivity > TimeSpan.FromMinutes(1))
        {
            context.Properties.Items[LastActivityItem] = now
                .ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            context.ShouldRenew = true;
        }
        var rotated = ItemTime(context.Properties, RotatedAtItem)
            ?? created;
        if (now - rotated > TimeSpan.FromMinutes(15))
            await RotateSessionAsync(context, config);
    }

    private static async Task RotateSessionAsync(
        CookieValidatePrincipalContext context, IConfiguration config)
    {
        var oldKey = BffSessionKeyResolver.Resolve(
            context.HttpContext, config);
        if (oldKey.Length == 0 || context.Principal is null) return;
        context.Properties.Items[RotatedAtItem] = DateTimeOffset.UtcNow
            .ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var store = context.HttpContext.RequestServices
            .GetRequiredService<BffSessionTicketStore>();
        var ticket = new AuthenticationTicket(
            context.Principal, context.Properties, CookieScheme);
        var newKey = await store.StoreAsync(ticket);
        await store.RenewAsync(oldKey,
            AliasTicket(context.Principal, context.Properties));
        context.HttpContext.Response.Cookies.Append(
            CookieName(config),
            BffSessionKeyResolver.Protect(context.HttpContext, newKey),
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = CookieSecure(config)
                    == CookieSecurePolicy.Always,
                Path = "/",
                IsEssential = true,
                Expires = context.Properties.ExpiresUtc
                    ?? DateTimeOffset.UtcNow.Add(SessionLifetime),
            });
        context.ShouldRenew = false;
    }

    private static async Task<bool> RefreshSessionAsync(
        CookieValidatePrincipalContext context, IConfiguration config)
    {
        var cookieKey = BffSessionKeyResolver.Resolve(
            context.HttpContext, config);
        var lockKey = cookieKey.Length > 0
            ? cookieKey
            : context.Principal?.FindFirst("sid")?.Value ?? "session";
        var gate = RefreshLocks.GetOrAdd(
            lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(context.HttpContext.RequestAborted);
        try
        {
            var currentRefresh =
                context.Properties.GetTokenValue("refresh_token") ?? "";
            if (await AdoptLatestTicketAsync(
                    context, cookieKey, currentRefresh))
                return true;
            var bff = context.HttpContext.RequestServices
                .GetRequiredService<IKeycloakBffService>();
            var tokens = await bff.RefreshAsync(
                currentRefresh, context.HttpContext.RequestAborted);
            if (tokens is null)
                return await AdoptLatestTicketAsync(
                    context, cookieKey, currentRefresh);
            var expiresAt = DateTimeOffset.UtcNow
                .AddSeconds(tokens.ExpiresIn);
            context.Properties.StoreTokens(
            [
                new AuthenticationToken
                {
                    Name = "access_token", Value = tokens.AccessToken,
                },
                new AuthenticationToken
                {
                    Name = "refresh_token", Value = tokens.RefreshToken,
                },
                new AuthenticationToken
                {
                    Name = "id_token",
                    Value = tokens.IdToken.Length > 0
                        ? tokens.IdToken
                        : context.Properties.GetTokenValue("id_token") ?? "",
                },
                new AuthenticationToken
                {
                    Name = "token_type", Value = "Bearer",
                },
                new AuthenticationToken
                {
                    Name = "expires_at",
                    Value = expiresAt.ToString(
                        "o", CultureInfo.InvariantCulture),
                },
            ]);
            var before = PrivilegeFingerprint(context.Principal);
            EnrichClaims(context.Principal, tokens.AccessToken);
            context.ShouldRenew = true;
            if (PrivilegeFingerprint(context.Principal) != before)
                context.Properties.Items[RotatedAtItem] = "0";
            if (cookieKey.Length > 0 && context.Principal is not null)
            {
                var store = context.HttpContext.RequestServices
                    .GetRequiredService<BffSessionTicketStore>();
                await store.RenewAsync(cookieKey,
                    new AuthenticationTicket(
                        context.Principal, context.Properties,
                        CookieScheme));
            }
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    private static AuthenticationTicket AliasTicket(
        ClaimsPrincipal principal, AuthenticationProperties properties)
    {
        var aliasProperties = new AuthenticationProperties(properties.Items)
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(60),
        };
        aliasProperties.StoreTokens(properties.GetTokens());
        return new AuthenticationTicket(
            principal, aliasProperties, CookieScheme);
    }

    private static async Task<bool> AdoptLatestTicketAsync(
        CookieValidatePrincipalContext context, string cookieKey,
        string currentRefresh)
    {
        if (cookieKey.Length == 0) return false;
        var store = context.HttpContext.RequestServices
            .GetRequiredService<BffSessionTicketStore>();
        var latest = await store.RetrieveAsync(cookieKey);
        var latestRefresh = latest?.Properties
            .GetTokenValue("refresh_token") ?? "";
        if (latest is null
            || latestRefresh.Length == 0
            || latestRefresh == currentRefresh)
            return false;
        context.ReplacePrincipal(latest.Principal);
        context.Properties.Items.Clear();
        foreach (var item in latest.Properties.Items)
            context.Properties.Items[item.Key] = item.Value;
        context.Properties.StoreTokens(latest.Properties.GetTokens());
        context.ShouldRenew = true;
        return true;
    }

    private static string PrivilegeFingerprint(
        ClaimsPrincipal? principal) =>
        string.Join('|',
            principal?.FindFirst("realm_access")?.Value ?? "",
            principal?.FindFirst("store_id")?.Value ?? "",
            principal?.FindFirst("papel")?.Value ?? "");

    private static void EnrichClaims(
        ClaimsPrincipal? principal, string accessToken)
    {
        if (principal?.Identity is not ClaimsIdentity identity
            || string.IsNullOrWhiteSpace(accessToken))
            return;
        JwtSecurityToken jwt;
        try
        {
            jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        }
        catch
        {
            return;
        }
        var previousAuthTime =
            identity.FindFirst("auth_time")?.Value ?? "";
        foreach (var type in new[]
                 {
                     "realm_access", "store_id", "loja", "papel",
                     "auth_time", ClaimTypes.Role,
                 })
        {
            foreach (var claim in identity.FindAll(type).ToList())
                identity.RemoveClaim(claim);
        }
        foreach (var claim in jwt.Claims)
        {
            if (claim.Type is "realm_access" or "store_id" or "loja")
                identity.AddClaim(new Claim(claim.Type, claim.Value));
            else if (claim.Type is "sid" or "preferred_username"
                         or "email" or "given_name" or "name"
                         or "auth_time"
                     && identity.FindFirst(claim.Type) is null)
                identity.AddClaim(new Claim(claim.Type, claim.Value));
        }
        if (identity.FindFirst("auth_time") is null
            && previousAuthTime.Length > 0)
            identity.AddClaim(new Claim("auth_time", previousAuthTime));
    }

    private static void AddLoginParameters(RedirectContext context)
    {
        if (context.Properties.Items.TryGetValue(
                "farolml_theme", out var theme)
            && theme is "claro" or "escuro")
            context.ProtocolMessage.SetParameter("farolml_theme", theme);
        if (context.Properties.Items.TryGetValue(
                "kc_idp_hint", out var provider)
            && !string.IsNullOrWhiteSpace(provider))
            context.ProtocolMessage.SetParameter("kc_idp_hint", provider);
        if (context.Properties.Items.TryGetValue(
                "login_hint", out var hint)
            && !string.IsNullOrWhiteSpace(hint))
            context.ProtocolMessage.SetParameter("login_hint", hint);
        if (context.Properties.Items.TryGetValue(
                "step_up", out var stepUp) && stepUp == "true")
            context.ProtocolMessage.SetParameter("max_age", "0");
        if (context.Properties.Items.TryGetValue(
                "kc_action", out var action)
            && action is "CONFIGURE_TOTP" or "UPDATE_PASSWORD")
            context.ProtocolMessage.SetParameter("kc_action", action);
    }

    private static string DeviceSignal(
        HttpContext http, IConfiguration config)
    {
        var risk = http.RequestServices
            .GetRequiredService<IDeviceRiskService>();
        return risk.SignalHash(
            http.Request.Headers.UserAgent.ToString(),
            SecurityHardening.ClientIp(http, config));
    }

    private static void ApplyDeviceRisk(
        CookieValidatePrincipalContext context, IConfiguration config)
    {
        var risk = context.HttpContext.RequestServices
            .GetRequiredService<IDeviceRiskService>();
        var stored = context.Properties.Items.TryGetValue(
            DeviceSignalItem, out var value) ? value ?? "" : "";
        var current = DeviceSignal(context.HttpContext, config);
        var level = risk.RiskLevel(stored, current);
        if (context.Principal?.Identity is ClaimsIdentity identity)
        {
            foreach (var claim in identity.FindAll("device_risk").ToList())
                identity.RemoveClaim(claim);
            identity.AddClaim(new Claim("device_risk", level));
        }
        if (stored.Length == 0)
        {
            context.Properties.Items[DeviceSignalItem] = current;
            context.ShouldRenew = true;
        }
    }

    private static string RewriteAuthority(
        string address, string authority, string publicAuthority) =>
        address.StartsWith(authority, StringComparison.OrdinalIgnoreCase)
            ? publicAuthority + address[authority.Length..]
            : address;

    private static string[] IssuerVariants(
        string authority, string publicAuthority) =>
    [
        authority,
        publicAuthority,
        authority.Replace("keycloak:8080", "localhost:8080"),
        authority.Replace("localhost:8080", "keycloak:8080"),
    ];

    private static DateTimeOffset? ItemTime(
        AuthenticationProperties properties, string name) =>
        properties.Items.TryGetValue(name, out var value)
        && long.TryParse(value, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    private static async Task WriteEnvelopeAsync(
        HttpContext http, int status, string code, string message)
    {
        if (http.Response.HasStarted) return;
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json; charset=utf-8";
        await http.Response.WriteAsJsonAsync(ApiResult.Fail(
            code, message, ApiEnvelopeMiddleware.CorrelationId(http)));
    }
}
