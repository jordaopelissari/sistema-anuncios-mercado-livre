using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class AdUpsertDto
{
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
    public string Stage { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Condition { get; set; } = "";
    public string CatalogProductId { get; set; } = "";
    public bool? CatalogListing { get; set; }

    public HashSet<string> SentFields { get; set; } = [];
}
