using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UpdateSettingsDto
{
    [JsonPropertyName("cadastro_start_field")]
    public string RegistrationStartField { get; set; } = "";
    public string Appearance { get; set; } = "";
    public int? PageSize { get; set; }
    public int? PricePageSize { get; set; }
    public int? ReportPageSize { get; set; }
    public int? RepublishPageSize { get; set; }
    public int? CatalogPageSize { get; set; }
    public decimal? SalesFeePercent { get; set; }
    public bool? AdTemplateEnabled { get; set; }
    public string AdTemplateHtml { get; set; } = "";
    [JsonPropertyName("store_id")]
    public string CompanyId { get; set; } = "";
    public int? PhotoLimitPerAd { get; set; }
    public int? PhotoLimitMax { get; set; }
    public double? AiConfidenceThreshold { get; set; }

    public double? MlRequestsPerSecondPerCompany { get; set; }
    public int? MlMaxConcurrentPerCompany { get; set; }
    public int? MlMaxConcurrentRequests { get; set; }
    public double? MlRequestsPerSecondOverride { get; set; }
    public int? MlMaxConcurrentOverride { get; set; }
    public HashSet<string> SentFields { get; set; } = [];
}
