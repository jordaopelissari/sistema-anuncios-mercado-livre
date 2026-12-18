using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record CountsDto(
    [property: JsonPropertyName("lojas")] long Companies,
    [property: JsonPropertyName("usuarios")] long Users,
    [property: JsonPropertyName("credenciais")] long Credentials,
    [property: JsonPropertyName("anuncios")] long Ads,
    [property: JsonPropertyName("solicitacoes")] long Requests,
    [property: JsonPropertyName("catalogos")] long CatalogItems,
    [property: JsonPropertyName("arquivos")] long Files);
