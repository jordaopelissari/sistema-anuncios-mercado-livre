using AutoMapper;
using FarolMl.Domain;
using FarolMl.Domain.Profiles;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FarolMl.Tests;

public sealed class CompanySettingsTests
{
    private static readonly Guid Mine = Guid.CreateVersion7();
    private static readonly Guid Other = Guid.CreateVersion7();

    private sealed class Fixture
    {
        public FakeSettingsRepository Global { get; } = new();
        public FakeCompanyRepository Companies { get; } = new();
        public FakePermissionService Permissions { get; } = new();
        public SettingsService Service { get; }

        public Fixture()
        {
            Global.Settings.InitialRegistrationField = "fotos";
            Global.Settings.ItemsPerPage = 10;
            Global.Settings.SaleFeePercent = 17m;
            Global.Settings.TemplateHtml = "<p>global</p>";
            Global.Settings.TemplateVersion = 3;
            Companies.Companies[Mine] = new CompanyDto
            {
                Id = Mine,
                SuperUserUsername = "lojista",
                InitialRegistrationField = "sku",
                ItemsPerPage = 20,
                SaleFeePercent = 12m,
                TemplateHtml = "<p>minha loja</p>",
                TemplateVersion = 7,
            };
            Companies.Companies[Other] = new CompanyDto
            {
                Id = Other,
                SuperUserUsername = "outro",
                ItemsPerPage = 50,
                TemplateHtml = "<p>outra loja</p>",
                TemplateVersion = 2,
            };
            Service = new SettingsService(
                Global, Companies, Permissions, new FakeCacheService(),
                new ConfigurationBuilder().Build());
        }
    }

    [Fact]
    public async Task GetReturnsCompanyMerchantSettings()
    {
        var fixture = new Fixture();
        var mine = await fixture.Service.GetAsync(Mine);
        var other = await fixture.Service.GetAsync(Other);
        var global = await fixture.Service.GetAsync(Guid.Empty);
        Assert.Equal("sku", mine.RegistrationStartField);
        Assert.Equal(20, mine.Pagination.PageSize);
        Assert.Equal(12m, mine.SalesFeePercent);
        Assert.Equal("<p>minha loja</p>", mine.AdTemplate.Html);
        Assert.Equal(7, mine.AdTemplate.Version);
        Assert.Equal(50, other.Pagination.PageSize);
        Assert.Equal("<p>outra loja</p>", other.AdTemplate.Html);
        Assert.Equal("fotos", global.RegistrationStartField);
        Assert.Equal("<p>global</p>", global.AdTemplate.Html);
    }

    [Fact]
    public async Task ManagerEditsOnlyOwnCompany()
    {
        var fixture = new Fixture();
        await fixture.Service.UpdateAsync(new UpdateSettingsDto
        {
            CompanyId = Mine,
            RegistrationStartField = "codigo_barras",
            PageSize = 50,
            CatalogPageSize = 15,
            SentFields =
            [
                "store_id", "cadastro_start_field", "page_size",
                "catalog_page_size",
            ],
        }, false, "lojista");
        Assert.Equal(
            "codigo_barras",
            fixture.Companies.Companies[Mine].InitialRegistrationField);
        Assert.Equal(50, fixture.Companies.Companies[Mine].ItemsPerPage);
        Assert.Equal(
            15, fixture.Companies.Companies[Mine].ItemsPerPageCatalog);
        Assert.Equal(50, fixture.Companies.Companies[Other].ItemsPerPage);
        Assert.Equal("fotos", fixture.Global.Settings.InitialRegistrationField);
        Assert.Equal(10, fixture.Global.Settings.ItemsPerPage);
        Assert.False(fixture.Global.Updated);
        Assert.Equal(1, fixture.Companies.SettingsUpdates);
    }

    [Fact]
    public async Task NonManagerCannotEditManagerFields()
    {
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(new UpdateSettingsDto
            {
                CompanyId = Mine,
                PageSize = 50,
                SentFields = ["store_id", "page_size"],
            }, false, "funcionario"));
        Assert.Equal(403, error.StatusCode);
        Assert.Equal(20, fixture.Companies.Companies[Mine].ItemsPerPage);
    }

    [Fact]
    public async Task MerchantFieldsWithoutStoreRequireAdmin()
    {
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(new UpdateSettingsDto
            {
                PageSize = 50,
                SentFields = ["page_size"],
            }, false, "lojista"));
        Assert.Equal(403, error.StatusCode);
        Assert.Equal(10, fixture.Global.Settings.ItemsPerPage);
    }

    [Fact]
    public async Task TemplateRequiresIdentityPermissionAndVersionsCompany()
    {
        var fixture = new Fixture();
        var dto = new UpdateSettingsDto
        {
            CompanyId = Mine,
            AdTemplateHtml = "<p>novo</p>",
            SentFields = ["store_id", "ad_template_html"],
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(dto, false, "lojista"));
        Assert.Equal(403, error.StatusCode);

        fixture.Permissions.Permission = new UserPermissionDto
        {
            CompanyId = Mine,
            Username = "lojista",
            CanEditIdentity = true,
        };
        var result = await fixture.Service.UpdateAsync(
            dto, false, "lojista");
        Assert.True(result.TemplateChanged);
        Assert.Equal(8, result.TemplateVersion);
        Assert.Equal(
            "<p>novo</p>", fixture.Companies.Companies[Mine].TemplateHtml);
        Assert.Equal(
            "<p>outra loja</p>",
            fixture.Companies.Companies[Other].TemplateHtml);
        Assert.Equal("<p>global</p>", fixture.Global.Settings.TemplateHtml);
        Assert.Equal(3, fixture.Global.Settings.TemplateVersion);
        Assert.False(fixture.Global.Updated);
    }

    [Fact]
    public async Task SalesFeeRequiresMarginPermission()
    {
        var fixture = new Fixture();
        var dto = new UpdateSettingsDto
        {
            CompanyId = Mine,
            SalesFeePercent = 9m,
            SentFields = ["store_id", "sales_fee_percent"],
        };
        var error = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(dto, false, "lojista"));
        Assert.Equal(403, error.StatusCode);

        fixture.Permissions.Permission = new UserPermissionDto
        {
            CompanyId = Mine,
            Username = "lojista",
            CanEditMargin = true,
        };
        await fixture.Service.UpdateAsync(dto, false, "lojista");
        Assert.Equal(9m, fixture.Companies.Companies[Mine].SaleFeePercent);
        Assert.Equal(17m, fixture.Global.Settings.SaleFeePercent);
    }

    [Fact]
    public async Task PlatformAndAdminCompanyFieldsRequireAdmin()
    {
        var fixture = new Fixture();
        var platform = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(new UpdateSettingsDto
            {
                MlMaxConcurrentRequests = 9,
                SentFields = ["ml_max_concurrent_requests"],
            }, false, "lojista"));
        Assert.Equal(403, platform.StatusCode);
        var adminCompany = await Assert.ThrowsAsync<AppException>(
            () => fixture.Service.UpdateAsync(new UpdateSettingsDto
            {
                CompanyId = Mine,
                PhotoLimitMax = 10,
                SentFields = ["store_id", "photo_limit_max"],
            }, false, "lojista"));
        Assert.Equal(403, adminCompany.StatusCode);
    }

    [Fact]
    public async Task AdminEditsGlobalDefaultsAndPlatformLimits()
    {
        var fixture = new Fixture();
        await fixture.Service.UpdateAsync(new UpdateSettingsDto
        {
            PageSize = 50,
            AdTemplateHtml = "<p>padrao novo</p>",
            MlMaxConcurrentRequests = 9,
            SentFields =
            [
                "page_size", "ad_template_html",
                "ml_max_concurrent_requests",
            ],
        }, true, "admin");
        Assert.Equal(50, fixture.Global.Settings.ItemsPerPage);
        Assert.Equal(
            "<p>padrao novo</p>", fixture.Global.Settings.TemplateHtml);
        Assert.Equal(4, fixture.Global.Settings.TemplateVersion);
        Assert.Equal(9, fixture.Global.Settings.MlMaxConcurrentRequests);
        Assert.True(fixture.Global.Updated);
        Assert.Equal(20, fixture.Companies.Companies[Mine].ItemsPerPage);
        Assert.Equal(0, fixture.Companies.SettingsUpdates);
    }

    [Fact]
    public async Task AdminEditsCompanyWithoutTouchingGlobal()
    {
        var fixture = new Fixture();
        await fixture.Service.UpdateAsync(new UpdateSettingsDto
        {
            CompanyId = Mine,
            PageSize = 10,
            PhotoLimitMax = 30,
            MlRequestsPerSecondOverride = 5,
            SentFields =
            [
                "store_id", "page_size", "photo_limit_max",
                "ml_requests_per_second_override",
            ],
        }, true, "admin");
        Assert.Equal(10, fixture.Companies.Companies[Mine].ItemsPerPage);
        Assert.Equal(30, fixture.Companies.Companies[Mine].MaxPhotosLimit);
        Assert.Equal(
            5, fixture.Companies.Companies[Mine]
                .MlRequestsPerSecondOverride);
        Assert.Equal(10, fixture.Global.Settings.ItemsPerPage);
        Assert.False(fixture.Global.Updated);
    }

    [Fact]
    public async Task RepublishUsesCompanyTemplate()
    {
        var fixture = new Fixture();
        var ads = new FakeAdRepository();
        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<DtoMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper();
        var service = new ReportService(
            ads, fixture.Companies, mapper, new FakeCacheService(),
            new FakeMlConnectionRepository(),
            new FakeIntegrationService());
        var result = await service.RepublishAdsWithNewIdentityAsync(
            Mine, [Guid.CreateVersion7()]);
        Assert.Equal(7, result.TemplateVersion);
        Assert.Equal(7, ads.RepublishVersion);
        Assert.True(ads.RepublishActive);
    }
}
