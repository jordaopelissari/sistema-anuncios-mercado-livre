using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using MpIa.Domain;

namespace MpIa.Service;

public sealed class AlwaysPaidPaymentVerificationService
    : IPaymentVerificationService
{
    public Task<PaymentVerificationDto> VerifyAsync(
        string email, string plan, CancellationToken ct = default) =>
        Task.FromResult(new PaymentVerificationDto(
            true, email.Trim().ToLowerInvariant(), plan));
}

public sealed class SignupService(
    ICompanyRepository companies,
    IUserRepository users,
    KeycloakProvisioningService keycloak,
    IPaymentVerificationService payment,
    CacheService cache,
    IConfiguration config) : ISignupService
{

    private bool GoogleSsoAvailable =>
        (config["Auth:Google:ClientId"] ?? "").Length > 0;

    public SignupOptionsDto GetOptions() => new(GoogleSsoAvailable);

    public Task<PaymentVerificationDto> VerifyPaymentAsync(
        string email, string plan, CancellationToken ct = default)
    {
        ValidateEmail(email);
        ValidatePlan(plan);
        return payment.VerifyAsync(email, plan, ct);
    }

    public async Task<SignupResponseDto> SignupAsync(
        SignupRequestDto dto, CancellationToken ct = default)
    {
        var companyName = dto.CompanyName.Trim();
        var ownerName = dto.OwnerName.Trim();
        var email = dto.Email.Trim().ToLowerInvariant();
        var plan = dto.Plan.Trim().ToLowerInvariant();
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
        if (secondFactor is not ("none" or "totp" or "passkey"))
            throw new AppException("Escolha o duplo fator: nenhum, autenticador ou biometria.");
        if (connection == "password" && dto.Password.Length < 8)
            throw new AppException("A senha precisa de pelo menos 8 caracteres.");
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
                "Este e-mail já tem uma conta no FarolML — acesse o sistema.");

        var companyId = await UniqueCompanyIdAsync(companyName, ct);
        var now = DateTime.UtcNow;
        var company = new Company
        {
            Id = companyId,
            Name = companyName,
            Tagline = "Painel de anúncios · Mercado Livre",
            SuperUserUsername = email,
            SuperUserEmail = email,
            Plan = plan,
            UpdatedAt = now,
        };
        await companies.CreateAsync(company, ct);

        var permission = new UserPermission
        {
            CompanyId = companyId,
            Username = email,
            Email = email,
            ConnectionMethod = connection,
            SecondFactor = connection == "google" ? "none" : secondFactor,
        };
        DomainRules.GrantPlanPermissions(permission, plan);
        await users.SavePermissionAsync(permission, ct);

        var credentialPassword = connection == "google"
            ? PasswordService.GeneratePassword(32)
            : dto.Password;
        await users.SaveCredentialAsync(new Credential
        {
            Username = email,
            CompanyId = companyId,
            Role = "comum",
            PasswordHash = PasswordService.Hash(credentialPassword),
            UpdatedAt = now,
        }, ct);

        var requiredActions = connection == "google"
            ? Array.Empty<string>()
            : secondFactor switch
            {
                "totp" => ["CONFIGURE_TOTP"],
                "passkey" => ["webauthn-register"],
                _ => Array.Empty<string>(),
            };
        var provisioned = await keycloak.CreateUserAsync(
            email, email,
            connection == "google" ? "" : dto.Password,
            "comum", companyId, ct, ownerName, requiredActions);

        await cache.InvalidateAsync(CacheService.CompaniesKey, ct);
        return new SignupResponseDto(
            true, companyId, companyName, email, email, plan,
            connection, permission.SecondFactor,
            provisioned, GoogleSsoAvailable);
    }

    private async Task<string> UniqueCompanyIdAsync(
        string companyName, CancellationToken ct)
    {
        var slug = Slugify(companyName);
        if (slug.Length < 2) slug = "loja";
        var candidate = slug;
        for (var suffix = 2;
             await companies.GetAsync(candidate, ct) is not null;
             suffix++)
            candidate = $"{slug}-{suffix}";
        return candidate;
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
