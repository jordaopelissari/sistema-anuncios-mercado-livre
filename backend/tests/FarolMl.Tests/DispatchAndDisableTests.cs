using System.Reflection;
using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Interfaces;
using FarolMl.Domain.Profiles;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class DispatchAndDisableTests
{
    private class StubProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod, object?[]? args)
        {
            var type = targetMethod!.ReturnType;
            if (type == typeof(Task)) return Task.CompletedTask;
            if (type.IsGenericType
                && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var resultType = type.GetGenericArguments()[0];
                object? value = resultType.IsGenericType
                    && resultType.GetGenericTypeDefinition()
                        == typeof(IReadOnlyList<>)
                    ? Activator.CreateInstance(
                        typeof(List<>).MakeGenericType(
                            resultType.GetGenericArguments()[0]))
                    : resultType.IsValueType
                        ? Activator.CreateInstance(resultType)
                        : null;
                return typeof(Task).GetMethod(
                        nameof(Task.FromResult))!
                    .MakeGenericMethod(resultType)
                    .Invoke(null, [value]);
            }
            return type.IsValueType
                ? Activator.CreateInstance(type)
                : null;
        }

        public static T Create<T>() where T : class =>
            DispatchProxy.Create<T, StubProxy>();
    }

    private static CompanyService CompanyService(
        FakeCompanyRepository companies,
        FakeConnectionService connection) => new(
        companies,
        StubProxy.Create<IUserRepository>(),
        StubProxy.Create<IFileRepository>(),
        new MapperConfiguration(
            cfg => cfg.AddProfile<DtoMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper(),
        new ConfigurationBuilder().Build(),
        StubProxy.Create<IKeycloakProvisioningService>(),
        StubProxy.Create<ISignupRepository>(),
        new FakeCacheService(),
        connection);

    [Fact]
    public async Task DisableRemovingLinkDisconnectsSeller()
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId, Active = true,
        };
        var connection = new FakeConnectionService();
        var service = CompanyService(companies, connection);

        await service.SetActiveAsync(
            companyId, false, "teste",
            removeMercadoLivreLink: true);

        Assert.False(companies.Companies[companyId].Active);
        Assert.Equal(1, connection.Disconnects);
        Assert.False(connection.Connected);
    }

    [Fact]
    public async Task DisableKeepingLinkDoesNotDisconnectSeller()
    {
        var companyId = Guid.CreateVersion7();
        var companies = new FakeCompanyRepository();
        companies.Companies[companyId] = new CompanyDto
        {
            Id = companyId, Active = true,
        };
        var connection = new FakeConnectionService();
        var service = CompanyService(companies, connection);

        await service.SetActiveAsync(companyId, false, "teste");

        Assert.False(companies.Companies[companyId].Active);
        Assert.Equal(0, connection.Disconnects);
        Assert.True(connection.Connected);
    }

    [Fact]
    public async Task DispatchTodayKeepsOverdueTodayAndNoDeadline()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(
            "America/Sao_Paulo");
        var today = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow, zone).Date;
        DateTime Deadline(int days) => TimeZoneInfo.ConvertTimeToUtc(
            today.AddDays(days).AddHours(18), zone);
        DispatchTodayItemDto Item(
            string order, DateTime? deadline, int quantity) => new(
            order, "ship-" + order, "comprador", "Produto " + order,
            "MLB" + order, "SKU" + order, quantity, 10m,
            10m * quantity, "paid", "ready_to_ship", "",
            deadline, false, DateTime.UtcNow);
        var companyId = Guid.CreateVersion7();
        var integration = new FakeIntegrationService
        {
            IsLocal = false,
        };
        integration.DispatchItems.AddRange(
        [
            Item("tomorrow", Deadline(1), 1),
            Item("today", Deadline(0), 2),
            Item("overdue", Deadline(-1), 3),
            Item("none", null, 4),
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
        var service = new ReportService(
            new FakeAdRepository(),
            new FakeSettingsRepository(),
            new MapperConfiguration(
                cfg => cfg.AddProfile<DtoMappingProfile>(),
                NullLoggerFactory.Instance).CreateMapper(),
            new FakeCacheService(),
            connections,
            integration);

        var result = await service.GetDispatchTodayAsync(companyId);

        Assert.Equal(
            ["overdue", "today", "none"],
            result.Items.Select(item => item.OrderId));
        Assert.True(result.Items[0].Overdue);
        Assert.False(result.Items[1].Overdue);
        Assert.Equal(3, result.TotalOrders);
        Assert.Equal(9, result.TotalUnits);
        Assert.Equal(90m, result.TotalAmount);
    }
}
