using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Filters;

public sealed class SeedOnlyAttribute : ServiceFilterAttribute
{
    public SeedOnlyAttribute() : base(typeof(SeedOnlyFilter))
    {
    }
}

public sealed class SeedOnlyFilter(ISeedService seed) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!seed.MockEnabled)
        {
            context.Result = new NotFoundResult();
            return;
        }
        await next();
    }
}
