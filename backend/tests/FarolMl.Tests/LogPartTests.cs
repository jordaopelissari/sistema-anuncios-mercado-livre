using FarolMl.Service.ServiceExtensions;
using Xunit;

namespace FarolMl.Tests;

public sealed class LogPartTests
{
    [Theory]
    [InlineData(
        "FarolMl.Service.ExternalServices.MercadoLivre.MercadoLivreOutboxService",
        "outbox")]
    [InlineData(
        "FarolMl.Service.ExternalServices.MercadoLivre.MercadoLivreApiIntegrationService",
        "ml")]
    [InlineData(
        "FarolMl.Service.ExternalServices.MercadoLivre.MercadoLivreSyncService",
        "sync")]
    [InlineData("FarolMl.Worker.Jobs.WebhookProcessingJob", "webhook")]
    [InlineData("FarolMl.Worker.Jobs.ImportJob", "sync")]
    [InlineData("FarolMl.Worker.Jobs.TokenRefreshJob", "auth")]
    [InlineData(
        "FarolMl.Service.ExternalServices.KeycloakProvisioningService",
        "auth")]
    [InlineData("FarolMl.Api.Middlewares.BffSessionReuseMiddleware", "auth")]
    [InlineData("FarolMl.Api.Controllers.V1.AdsController", "api")]
    [InlineData("FarolMl.Worker.Program", "worker")]
    public void CategoryMapsToApplicationPart(
        string category, string expected) =>
        Assert.Equal(expected, LogPart.FromCategory(category));
}
