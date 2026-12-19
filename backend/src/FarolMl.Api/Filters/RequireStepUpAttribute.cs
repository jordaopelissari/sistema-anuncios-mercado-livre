using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FarolMl.Api.Filters;

public sealed class RequireStepUpAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var authTime = context.HttpContext.User
            .FindFirst("auth_time")?.Value;
        var fresh = long.TryParse(authTime, out var seconds)
            && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds
                <= 600;
        if (context.HttpContext.User.FindFirst("device_risk")?.Value
                == "elevated"
            || !fresh)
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
