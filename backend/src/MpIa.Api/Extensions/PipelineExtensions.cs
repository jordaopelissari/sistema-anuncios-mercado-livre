using MpIa.Api.Middlewares;

namespace MpIa.Api.Extensions;

public static class PipelineExtensions
{
    public static WebApplication UseFarolMlPipeline(this WebApplication app)
    {
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        if (app.Configuration.GetValue(
                "Security:TrustForwardedHeaders", false))
            app.UseForwardedHeaders();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCors("Front");
        app.UseRateLimiter();
        var exposeSwagger = app.Environment.IsDevelopment()
            || app.Configuration.GetValue("Security:ExposeSwagger", false);
        if (exposeSwagger)
        {
            app.UseSwagger();
            app.UseSwaggerUI(o =>
            {
                o.SwaggerEndpoint("/swagger/v1/swagger.json", "MpIa.Api v1");
                o.DocumentTitle = "MpIa.Api — Swagger";
            });
        }
        app.UseAuthentication();
        app.UseMiddleware<ExampleUserGuardMiddleware>();
        app.UseAuthorization();
        app.UseMiddleware<AntiforgeryFailureMiddleware>();
        app.UseAntiforgery();
        return app;
    }
}
