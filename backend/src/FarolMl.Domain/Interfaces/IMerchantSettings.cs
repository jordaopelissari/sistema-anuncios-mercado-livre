namespace FarolMl.Domain.Interfaces;

public interface IMerchantSettings
{
    string InitialRegistrationField { get; set; }
    string Appearance { get; set; }
    bool TemplateActive { get; set; }
    string TemplateHtml { get; set; }
    int TemplateVersion { get; set; }
    decimal SaleFeePercent { get; set; }
    int ItemsPerPage { get; set; }
    int ItemsPerPagePrices { get; set; }
    int ItemsPerPageReports { get; set; }
    int ItemsPerPageRepublish { get; set; }
    int ItemsPerPageCatalog { get; set; }
}
