using FarolMl.Api.Middlewares;

namespace FarolMl.Api.Extensions;

public static class PipelineExtensions
{
    public static WebApplication UseFarolMlPipeline(this WebApplication app)
    {
        app.UseMiddleware<ApiEnvelopeMiddleware>();
        app.UseExceptionHandler();
        app.UseRouting();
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
                o.SwaggerEndpoint("/swagger/v1/swagger.json", "FarolMl.Api v1");
                o.DocumentTitle = "FarolMl.Api — Swagger";
            });
        }
        app.UseMiddleware<BffSessionReuseMiddleware>();
        app.UseAuthentication();
        app.UseMiddleware<ExampleUserGuardMiddleware>();
        app.UseMiddleware<StoreAccessMiddleware>();
        app.UseMiddleware<MercadoLivreLinkGateMiddleware>();
        app.UseMiddleware<AuthenticatedRateLimitMiddleware>();
        app.UseAuthorization();
        app.UseMiddleware<AntiforgeryFailureMiddleware>();
        app.UseAntiforgery();
        return app;
    }
}
