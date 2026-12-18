namespace FarolMl.Repository.Entities;

public class Ad
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Title { get; set; } = "";
    public string PhotoKey { get; set; } = "";
    public decimal? Price { get; set; }
    public int? Stock { get; set; }
    public string Sku { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string OemCode { get; set; } = "";

    public string MlId { get; set; } = "";

    public string Stage { get; set; } = "fotos";
    public string Notes { get; set; } = "";

    public int? TemplateVersion { get; set; }
    public bool? TemplateActive { get; set; }

    public DateTime? TemplateRepublishedAt { get; set; }

    public decimal? MarketPrice { get; set; }

    public string MlSyncStatus { get; set; } = "";
    public string MlSyncMessage { get; set; } = "";

    public string Condition { get; set; } = "novo";

    public string CatalogProductId { get; set; } = "";
    public bool CatalogListing { get; set; }

    public int Visits { get; set; }
    public int SalesCount { get; set; }
    public DateTime? PublishedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public bool TemplateOutdated { get; set; }
}
