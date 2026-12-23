using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using FarolMl.Domain;
using FarolMl.Domain.Enums;

using FarolMl.Domain.Interfaces;

using FarolMl.Service.ExternalServices;

namespace FarolMl.Service.Services;

public sealed class SignupService(
    ICompanyRepository companies,
    ISignupRepository signup,
    IKeycloakProvisioningService keycloak,
    IPaymentVerificationService payment,
    IPaymentCheckoutService paymentCheckout,
    ICacheService cache,
    IConfiguration config) : ISignupService
{

    private bool PublicEnabled =>
        config.GetValue("Signup:PublicEnabled", false);

    private bool EmailActivationAvailable =>
        config.GetValue("Signup:EmailActivationEnabled", false);

    private bool PaymentAvailable =>
        config.GetValue("MercadoLivre:UseLocalIntegration", true)
        || config.GetValue("Signup:AllowUnverifiedPayment", false)
        || payment.CheckoutAvailable;

    private string EffectivePlan(string requested)
    {
        var forced = (config["Signup:ForcedPlan"] ?? "")
            .Trim().ToLowerInvariant();
        return forced.Length > 0 ? forced : requested;
    }

    private void EnsurePublicEnabled()
    {
        if (!PublicEnabled)
            throw new AppException(
                "O cadastro público está temporariamente fechado. " +
                "Fale com a equipe do FarolML para assinar.",
                "signup_closed", 503);
        if (!PaymentAvailable)
            throw new AppException(
                "A cobrança dos planos ainda não está liberada. " +
                "Fale com a equipe do FarolML para assinar.",
                "payment_not_available", 503);
    }

    private void EnsureEmailActivationAvailable()
    {
        if (!EmailActivationAvailable)
            throw new AppException(
                "O e-mail de ativação ainda não está liberado. " +
                "Fale com a equipe do FarolML para assinar.",
                "email_activation_not_available", 503);
    }

    private bool GoogleSsoAvailable =>
        (config["Auth:Google:ClientId"] ?? "").Length > 0;

    public SignupOptionsDto GetOptions() => new(
        GoogleSsoAvailable,
        PublicEnabled,
        EmailActivationAvailable,
        PaymentAvailable,
        payment.CheckoutAvailable);

    public Task<PaymentVerificationDto> VerifyPaymentAsync(
        string email, string plan, CancellationToken ct = default)
    {
        EnsurePublicEnabled();
        ValidateEmail(email);
        var effectivePlan = EffectivePlan(plan.Trim().ToLowerInvariant());
        ValidatePlan(effectivePlan);
        return payment.VerifyAsync(
            email.Trim().ToLowerInvariant(), effectivePlan, ct);
    }

    public Task<PaymentCheckoutResponseDto> CreatePaymentCheckoutAsync(
        string email, string plan, CancellationToken ct = default)
    {
        EnsurePublicEnabled();
        ValidateEmail(email);
        var effectivePlan = EffectivePlan(plan.Trim().ToLowerInvariant());
        ValidatePlan(effectivePlan);
        return paymentCheckout.CreateCheckoutAsync(
            email.Trim().ToLowerInvariant(), effectivePlan, ct);
    }

    public async Task<SignupResponseDto> SignupAsync(
        SignupRequestDto dto, CancellationToken ct = default)
    {
        var companyName = dto.CompanyName.Trim();
        var ownerName = dto.OwnerName.Trim();
        var email = dto.Email.Trim().ToLowerInvariant();
        EnsurePublicEnabled();
        var plan = EffectivePlan(dto.Plan.Trim().ToLowerInvariant());
        var connection = dto.ConnectionMethod.Trim().ToLowerInvariant();
        var secondFactor = dto.SecondFactor.Trim().ToLowerInvariant();

        if (companyName.Length < 2)
            throw new AppException("Digite o nome da loja.");
        if (ownerName.Length < 2)
            throw new AppException("Digite o nome do responsável pela loja.");
        ValidateEmail(email);
        ValidatePlan(plan);
        if (connection is not ("google" or "password"))
            throw new AppException("Escolha como você vai entrar: Google ou e-mail e senha.");
        if (secondFactor is not ("none" or "totp"))
            throw new AppException("Escolha o duplo fator: nenhum ou autenticador.");
        if (connection == "password")
            EnsureEmailActivationAvailable();
        if (connection == "google" && !GoogleSsoAvailable)
            throw new AppException(
                "A entrada com Google ainda não está ligada — cadastre com e-mail e senha.");

        var verification = await payment.VerifyAsync(email, plan, ct);
        if (!verification.Paid)
            throw new AppException(
                "Não encontramos o pagamento deste plano para este e-mail.");
        if (verification.Email != email)
            throw new AppException(
                "O pagamento está registrado para outro e-mail — cadastre com ele.");

        if (await companies.IsSignupEmailTakenAsync(email, ct))
            throw new AppException(
                "Este e-mail já tem uma conta no FarolML — acesse o sistema.",
                "conflict", 409);

        var now = DateTime.UtcNow;
        var credentialPassword = PasswordService.GeneratePassword(32);
        var passwordHash = PasswordService.Hash(credentialPassword);
        var slug = Slugify(companyName);
        if (slug.Length < 2) slug = "loja";
        var companyId = Guid.CreateVersion7();
        var requiredActions = connection == "google"
            ? Array.Empty<string>()
            : secondFactor switch
            {
                "totp" => ["VERIFY_EMAIL", "UPDATE_PASSWORD", "CONFIGURE_TOTP"],
                _ => ["VERIFY_EMAIL", "UPDATE_PASSWORD"],
            };
        var provisioning = connection == "google"
            ? await keycloak.CreateUserAsync(
                email, email, "", "comum", companyId, ct,
                ownerName, requiredActions)
            : await keycloak.CreateUserWithPasswordSetupEmailAsync(
                email, email, "comum", companyId, ct,
                ownerName, requiredActions);
        if (provisioning == KeycloakProvisioningStatus.Conflict)
            throw new AppException(
                "Este e-mail já tem um acesso criado — entre com ele ou fale com a equipe do FarolML.",
                "identity_conflict", 409);
        if (provisioning != KeycloakProvisioningStatus.Created)
            throw new AppException(
                "Não foi possível liberar o seu acesso agora. A loja não foi criada; tente de novo em alguns instantes.",
                "identity_provisioning_failed", 503);

        var created = false;
        for (var suffix = 1; suffix <= 20 && !created; suffix++)
        {
            var candidate = suffix == 1 ? slug : $"{slug}-{suffix}";
            var company = new CompanyDto
            {
                Id = companyId,
                Slug = candidate,
                Name = companyName,
                Tagline = "Painel de anúncios · Mercado Livre",
                SuperUserUsername = email,
                SuperUserEmail = email,
                Plan = plan,
                UpdatedAt = now,
            };
            var permission = new UserPermissionDto
            {
                CompanyId = companyId,
                Username = email,
                Email = email,
                ConnectionMethod = connection,
                SecondFactor = connection == "google" ? "none" : secondFactor,
            };
            DomainRules.GrantPlanPermissions(permission, plan);
            created = await signup.CreateCompanyAsync(
                company, permission, passwordHash, now, ct);
            if (!created
                && await companies.IsSignupEmailTakenAsync(email, ct))
                throw new AppException(
                    "Este e-mail já tem uma conta no FarolML — acesse o sistema.");
        }
        if (!created)
            throw new AppException(
                "Não foi possível criar a loja agora. Tente de novo.");

        await payment.ConsumeAsync(email, plan, ct);
        await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
        return new SignupResponseDto(
            true, companyId, companyName, email, email, plan,
            connection, connection == "google" ? "none" : secondFactor,
            true, GoogleSsoAvailable, connection == "password");
    }

    private static string Slugify(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c)
                == UnicodeCategory.NonSpacingMark)
                continue;
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
                builder.Append(lower);
            else if (builder.Length > 0 && builder[^1] != '-')
                builder.Append('-');
        }
        return builder.ToString().Trim('-');
    }

    private static void ValidateEmail(string email)
    {
        var value = email.Trim();
        var at = value.IndexOf('@');
        if (at < 1 || value.IndexOf('.', at) < at + 2
            || value.Contains(' '))
            throw new AppException("Digite um e-mail válido.");
    }

    private static void ValidatePlan(string plan)
    {
        if (!DomainRules.IsValidPlan(plan.Trim().ToLowerInvariant()))
            throw new AppException("Escolha um plano: Básico, Médio ou Completo.");
    }
}
