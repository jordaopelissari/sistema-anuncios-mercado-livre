using FarolMl.Domain;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Middlewares;

public sealed class ExampleUserGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ISeedService seed)
    {
        var username = context.User.FindFirst("preferred_username")?.Value ?? "";
        if (!seed.MockEnabled
            && context.User.Identity?.IsAuthenticated == true
            && DomainRules.IsExampleUser(username))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Usuário de exemplo não acessa com o mock desligado.",
                code = "example_user_mock_disabled",
            });
            return;
        }
        await next(context);
    }
}
