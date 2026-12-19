namespace FarolMl.Domain;

public static class DomainRules
{
    public static readonly string[] AllStages =
        ["fotos", "cadastro", "revisao", "publicado", "pausado", "finalizado"];

    public static bool IsIdentityOutdated(AdDto ad, SettingsDto currentSettings)
    {
        if (ad.Stage is not ("publicado" or "pausado")) return false;
        return (ad.TemplateVersion ?? 1) != currentSettings.TemplateVersion
            || (ad.TemplateActive ?? true) != currentSettings.TemplateActive;
    }

    public static readonly string[] ExampleUsernames =
        ["otavio", "jordao", "douglas", "joao"];

    public static bool IsExampleUser(string username) =>
        ExampleUsernames.Contains(username, StringComparer.OrdinalIgnoreCase);

    public const string PlanBasic = "basic";
    public const string PlanMedium = "medium";
    public const string PlanComplete = "complete";

    public static bool IsValidPlan(string plan) =>
        plan is PlanBasic or PlanMedium or PlanComplete;

    public static void GrantAllPermissions(UserPermissionDto user) =>
        GrantPlanPermissions(user, PlanComplete);

    public static void GrantPlanPermissions(UserPermissionDto user, string plan)
    {
        var medium = plan is PlanMedium or PlanComplete;
        var complete = plan is PlanComplete;

        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice =
        user.CanEditBanner = user.CanViewReports =
        user.CanAnswerQuestions = user.CanConnectMercadoLivre = true;

        user.CanValidatePrice = user.CanUseBarcodeLookup =
        user.CanUseCatalogDispute = user.CanEditIdentity =
        user.CanEditMargin = medium;

        user.CanUseAiPhoto = user.CanUseAnswerSuggestion =
        user.CanEditAiIndex = user.CanEditPhotoLimit = complete;
        user.UpdatedAt = DateTime.UtcNow;
    }

    public static bool PlanAllows(string plan, Func<UserPermissionDto, bool> flag)
    {
        var probe = new UserPermissionDto();
        GrantPlanPermissions(probe, plan);
        return flag(probe);
    }

    public static void GrantDefaultPermissionsForNewUser(UserPermissionDto user)
    {
        user.CanCreateAds = user.CanPublishAds = user.CanChangePrice = user.CanEditIdentity =
        user.CanEditBanner = user.CanEditMargin = user.CanEditPhotoLimit = user.CanEditAiIndex =
        user.CanValidatePrice = user.CanViewReports =
        user.CanAnswerQuestions = user.CanUseAnswerSuggestion =
        user.CanConnectMercadoLivre = user.CanUseBarcodeLookup =
        user.CanUseCatalogDispute = user.CanUseAiPhoto = false;
        user.UpdatedAt = DateTime.UtcNow;
    }
}
