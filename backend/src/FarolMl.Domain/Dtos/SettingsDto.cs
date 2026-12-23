using FarolMl.Domain.Interfaces;

namespace FarolMl.Domain;

public class SettingsDto : IMerchantSettings
{
    public Guid Id { get; set; } = SeedIds.SettingsId;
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

    public double? MlRequestsPerSecondPerCompany { get; set; }
    public int? MlMaxConcurrentPerCompany { get; set; }
    public int? MlMaxConcurrentRequests { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
