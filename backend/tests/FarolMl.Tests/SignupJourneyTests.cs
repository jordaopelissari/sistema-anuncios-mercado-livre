using FarolMl.Domain;
using FarolMl.Domain.Enums;
using FarolMl.Domain.Interfaces;
using FarolMl.Service.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FarolMl.Tests;

public sealed class SignupJourneyTests
{
    private sealed class FakeSignupRepository : ISignupRepository
    {
        public CompanyDto? Company { get; private set; }

        public Task<bool> CreateCompanyAsync(
            CompanyDto company, UserPermissionDto permission,
            string passwordHash, DateTime now,
            CancellationToken ct = default)
        {
            Company = company;
            return Task.FromResult(true);
        }
    }

    private sealed class FakePayment : IPaymentVerificationService
    {
        public bool CheckoutAvailable => false;

        public Task<PaymentVerificationDto> VerifyAsync(
            string email, string plan, CancellationToken ct = default) =>
            Task.FromResult(new PaymentVerificationDto(true, email, plan));

        public Task ConsumeAsync(
            string email, string plan, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class FakePaymentCheckout : IPaymentCheckoutService
    {
        public Task<PaymentCheckoutResponseDto> CreateCheckoutAsync(
            string email, string plan, CancellationToken ct = default) =>
            throw new AppException(
                "A cobrança dos planos ainda não está liberada.",
                "payment_not_available", 503);
    }

    private sealed class FakeKeycloak : IKeycloakProvisioningService
    {
        public int PasswordSetupEmails { get; private set; }
        public string[] RequiredActions { get; private set; } = [];

        public Task<KeycloakProvisioningStatus> CreateUserAsync(
            string username, string email, string password, string role,
            Guid companyId, CancellationToken ct = default,
            string displayName = "", string[]? requiredActions = null) =>
            Task.FromResult(KeycloakProvisioningStatus.Created);

        public Task<KeycloakProvisioningStatus>
            CreateUserWithPasswordSetupEmailAsync(
                string username, string email, string role,
                Guid companyId, CancellationToken ct = default,
                string displayName = "", string[]? requiredActions = null)
        {
            PasswordSetupEmails++;
            RequiredActions = requiredActions ?? [];
            return Task.FromResult(KeycloakProvisioningStatus.Created);
        }

        public Task<bool> UpdatePasswordAsync(
            string username, string newPassword,
            CancellationToken ct = default, bool temporary = false) =>
            Task.FromResult(true);

        public Task<bool> RevokeUserSessionsAsync(
            string username, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<bool> SetUserEnabledAsync(
            string username, bool enabled,
            CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> AddRequiredActionAsync(
            string username, string action,
            CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> SetSecondFactorAsync(
            string username, bool totpEnabled,
            CancellationToken ct = default) => Task.FromResult(true);
    }

    private static SignupService Service(
        FakeSignupRepository signup, FakeKeycloak keycloak,
        Dictionary<string, string?> values) =>
        new(
            new FakeCompanyRepository(),
            signup,
            keycloak,
            new FakePayment(),
            new FakePaymentCheckout(),
            new FakeCacheService(),
            new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build());

    private static Dictionary<string, string?> ReadyConfig() => new()
    {
        ["Signup:PublicEnabled"] = "true",
        ["Signup:AllowUnverifiedPayment"] = "true",
        ["Signup:EmailActivationEnabled"] = "true",
        ["MercadoLivre:UseLocalIntegration"] = "false",
    };

    private static SignupRequestDto Request() => new()
    {
        CompanyName = "Loja Teste",
        OwnerName = "Cliente Teste",
        Email = "cliente@loja.com.br",
        Plan = "complete",
        ConnectionMethod = "password",
        SecondFactor = "none",
    };

    [Fact]
    public async Task PasswordSignupSendsEmailToCreatePassword()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var service = Service(signup, keycloak, ReadyConfig());

        var result = await service.SignupAsync(Request());

        Assert.True(result.ActivationEmailSent);
        Assert.Equal(1, keycloak.PasswordSetupEmails);
        Assert.Contains("VERIFY_EMAIL", keycloak.RequiredActions);
        Assert.Contains("UPDATE_PASSWORD", keycloak.RequiredActions);
        Assert.NotNull(signup.Company);
        Assert.Equal("complete", signup.Company!.Plan);
    }

    [Fact]
    public async Task PasswordSignupClosedWithoutEmailActivation()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var config = ReadyConfig();
        config["Signup:EmailActivationEnabled"] = "false";
        var service = Service(signup, keycloak, config);

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.SignupAsync(Request()));

        Assert.Equal("email_activation_not_available", error.Code);
        Assert.Equal(0, keycloak.PasswordSetupEmails);
        Assert.Null(signup.Company);
    }

    [Fact]
    public async Task SignupClosedWithoutPaymentRoute()
    {
        var signup = new FakeSignupRepository();
        var keycloak = new FakeKeycloak();
        var config = ReadyConfig();
        config["Signup:AllowUnverifiedPayment"] = "false";
        config["Signup:PaymentGatewayEnabled"] = "true";
        var service = Service(signup, keycloak, config);

        var error = await Assert.ThrowsAsync<AppException>(
            () => service.SignupAsync(Request()));

        Assert.Equal("payment_not_available", error.Code);
        Assert.Null(signup.Company);
    }

    [Fact]
    public void OptionsExposeJourneyReadiness()
    {
        var service = Service(
            new FakeSignupRepository(), new FakeKeycloak(), ReadyConfig());

        var options = service.GetOptions();

        Assert.True(options.PublicEnabled);
        Assert.True(options.EmailActivationAvailable);
        Assert.True(options.PaymentAvailable);
    }
}
