namespace FarolMl.Repository.Entities;

public class CatalogItem
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Title { get; set; } = "";
    public string Vehicle { get; set; } = "";
    public string Years { get; set; } = "";
    public string Side { get; set; } = "";
    public string Condition { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string Oem { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string PhotoKey { get; set; } = "";
}
