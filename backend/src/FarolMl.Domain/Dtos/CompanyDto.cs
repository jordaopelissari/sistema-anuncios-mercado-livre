using FarolMl.Domain.Interfaces;

namespace FarolMl.Domain;

public class CompanyDto : IMerchantSettings
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "preto";
    public string Logo { get; set; } = "exemplo";
    public Guid? CustomLogoKey { get; set; }

    public string SuperUserUsername { get; set; } = "";
    public string SuperUserEmail { get; set; } = "";
    public bool SuperUserDisabled { get; set; }

    public string Plan { get; set; } = "complete";

    public bool Active { get; set; } = true;
    public string InactiveReason { get; set; } = "";

    public int PhotosPerAdLimit { get; set; } = 50;
    public int MaxPhotosLimit { get; set; } = 50;
    public double AiConfidenceIndex { get; set; } = 0.65;

    public string InitialRegistrationField { get; set; } = "fotos";
    public string Appearance { get; set; } = "preto";
    public bool TemplateActive { get; set; } = true;
    public string TemplateHtml { get; set; } = "";
    public int TemplateVersion { get; set; } = 1;
    public decimal SaleFeePercent { get; set; } = 17m;
    public int ItemsPerPage { get; set; } = 10;
    public int ItemsPerPagePrices { get; set; } = 10;
    public int ItemsPerPageReports { get; set; } = 10;
    public int ItemsPerPageRepublish { get; set; } = 10;
    public int ItemsPerPageCatalog { get; set; } = 5;

    public double? MlRequestsPerSecondOverride { get; set; }
    public int? MlMaxConcurrentOverride { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string[] Members { get; set; } = [];
}
