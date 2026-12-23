using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Profiles;
using FarolMl.Service.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class SalesStatusTests
{
    private static ReportService Service(
        FakeIntegrationService integration,
        FakeMlConnectionRepository connections) => new(
        new FakeAdRepository(),
        new FakeSettingsRepository(),
        new MapperConfiguration(
            cfg => cfg.AddProfile<DtoMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper(),
        new FakeCacheService(),
        connections,
        integration);

    private static SalesStatusItemDto Item(
        string order, string orderStatus, string shipmentStatus,
        string shipmentSubstatus, int quantity, decimal unitPrice,
        int daysAgo) => new(
        order, "ship-" + order, "comprador", "Produto " + order,
        "MLB" + order, "SKU" + order, quantity, unitPrice,
        unitPrice * quantity, orderStatus, shipmentStatus,
        shipmentSubstatus,
        SalesStatusCategory.Of(
            orderStatus, shipmentStatus, shipmentSubstatus),
        DateTime.UtcNow.AddDays(-daysAgo), null);

    [Theory]
    [InlineData("cancelled", "", "", "cancelled")]
    [InlineData("paid", "cancelled", "", "cancelled")]
    [InlineData("paid", "delivered", "returned_to_sender", "returned")]
    [InlineData("paid", "not_delivered", "", "not_delivered")]
    [InlineData("paid", "delivered", "", "paid")]
    [InlineData("payment_required", "", "", "payment_required")]
    [InlineData("", "", "", "unknown")]
    public void CategoryClassifiesCancelReturnAndStatus(
        string order, string shipment, string substatus, string expected) =>
        Assert.Equal(
            expected, SalesStatusCategory.Of(order, shipment, substatus));

    [Fact]
    public async Task SalesStatusSummarizesByCategory()
    {
        var companyId = Guid.CreateVersion7();
        var integration = new FakeIntegrationService
        {
            IsLocal = false,
            SalesStatusTotalOrders = 250,
            SalesStatusTruncated = true,
        };
        integration.SalesStatusItems.AddRange(
        [
            Item("paid-1", "paid", "delivered", "", 2, 10m, 1),
            Item("cancel-1", "cancelled", "", "", 1, 30m, 2),
            Item("return-1", "paid", "delivered",
                "returned_to_sender", 3, 5m, 3),
            Item("paid-1", "paid", "delivered", "", 1, 7m, 1),
        ]);
        var connections = new FakeMlConnectionRepository
        {
            Connection = new MlConnectionDto
            {
                CompanyId = companyId,
                MlUserId = 123,
                Status = "connected",
            },
        };

        var result = await Service(integration, connections)
            .GetSalesStatusAsync(companyId, 30);

        Assert.Equal(
            ["cancelled", "returned", "paid"],
            result.Summary.Select(row => row.Category));
        Assert.Equal(3, result.TotalOrders);
        Assert.Equal(7, result.TotalUnits);
        Assert.Equal(72m, result.TotalAmount);
        Assert.Equal(250, result.TotalOrdersInPeriod);
        Assert.True(result.Truncated);
        Assert.Equal(30, result.PeriodDays);
        Assert.False(result.LocalIntegration);
        var paid = result.Summary.Single(row => row.Category == "paid");
        Assert.Equal(1, paid.TotalOrders);
        Assert.Equal(3, paid.TotalUnits);
        Assert.Equal(27m, paid.TotalAmount);
    }

    [Fact]
    public async Task SalesStatusLocalIntegrationIsEmptyAndHonest()
    {
        var integration = new FakeIntegrationService { IsLocal = true };
        var result = await Service(
                integration, new FakeMlConnectionRepository())
            .GetSalesStatusAsync(Guid.CreateVersion7(), 500);

        Assert.Empty(result.Items);
        Assert.Empty(result.Summary);
        Assert.True(result.LocalIntegration);
        Assert.Equal(90, result.PeriodDays);
    }

    [Fact]
    public async Task SalesStatusWithoutConnectionRequiresMlLink()
    {
        var integration = new FakeIntegrationService { IsLocal = false };
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Service(integration, new FakeMlConnectionRepository())
                .GetSalesStatusAsync(Guid.CreateVersion7(), 30));

        Assert.Equal("ml_link_required", error.Code);
        Assert.Equal(403, error.StatusCode);
    }
}
