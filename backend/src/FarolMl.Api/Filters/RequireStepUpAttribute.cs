using Microsoft.AspNetCore.Mvc;
using FarolMl.Api.Extensions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FarolMl.Api.Filters;

public sealed class RequireStepUpAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var authTime = context.HttpContext.User
            .FindFirst("auth_time")?.Value;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var fresh = long.TryParse(authTime, out var seconds)
            && now - seconds <= 600;
        var accessLinkIssuedAt = context.HttpContext.User
            .FindFirst("access_link_issued_at")?.Value;
        var accessLinkFresh = context.HttpContext.User
                .FindFirst("access_link")?.Value == "true"
            && long.TryParse(accessLinkIssuedAt, out var issuedAt)
            && now - issuedAt
                <= AuthenticationExtensions.AccessLinkStepUpWindow
                    .TotalSeconds;
        if (context.HttpContext.User.FindFirst("device_risk")?.Value
                == "elevated"
            || (!fresh && !accessLinkFresh))
        {
            context.Result = new ObjectResult(new
            {
                error = "Confirme sua identidade para continuar.",
                code = "step_up_required",
            })
            {
                StatusCode = StatusCodes.Status403Forbidden,
            };
        }
    }
}
