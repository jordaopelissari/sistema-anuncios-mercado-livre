namespace MpIa.Domain.Interfaces;

public interface ICatalogAiService
{
    Task<IdentificationResult> IdentifyAsync(string photoKey, string sku);
}
