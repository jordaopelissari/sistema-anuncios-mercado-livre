using System.Text.Json;
using System.Text.Json.Nodes;

namespace MpIa.Api.Actions;

/// <summary>
/// O mapa nome → handler de TODAS as actions. É o protocolo que o front já
/// fala: POST /actions { "action": "listAds", "args": { ... } }.
/// Para criar uma action nova: escreva o handler numa classe de Actions/ e
/// registre UMA linha aqui.
/// </summary>
public static class Dispatcher
{
    public static readonly Dictionary<string, Func<ActionContext, JsonElement, Task<JsonNode>>> Todas = new()
    {
        ["login"] = AuthELojasActions.Login,

        ["listAds"] = AnunciosActions.ListAds,
        ["getReportAds"] = AnunciosActions.GetReportAds,
        ["getRepublishQueue"] = AnunciosActions.GetRepublishQueue,
        ["getRepublishCount"] = AnunciosActions.GetRepublishCount,
        ["republishAdsWithNewIdentity"] = AnunciosActions.RepublishAdsWithNewIdentity,
        ["createAd"] = AnunciosActions.CreateAd,
        ["updateAd"] = AnunciosActions.UpdateAd,
        ["setAdStage"] = AnunciosActions.SetAdStage,
        ["deleteAd"] = AnunciosActions.DeleteAd,
        ["seedExampleAds"] = AnunciosActions.SeedExampleAds,
        ["seedPlatform"] = AnunciosActions.SeedPlatform,
        ["seedUniaoCatalog300"] = AnunciosActions.SeedUniaoCatalog300,

        ["getBanner"] = AuthELojasActions.GetBanner,
        ["updateBanner"] = AuthELojasActions.UpdateBanner,
        ["uploadBannerLogo"] = AuthELojasActions.UploadBannerLogo,
        ["getStores"] = AuthELojasActions.GetStores,
        ["saveStoreManager"] = AuthELojasActions.SaveStoreManager,
        ["replaceStoreManager"] = AuthELojasActions.ReplaceStoreManager,
        ["setStoreActive"] = AuthELojasActions.SetStoreActive,
        ["setStoreManagerDisabled"] = AuthELojasActions.SetStoreManagerDisabled,

        ["getUserPermissions"] = UsuariosEConfigActions.GetUserPermissions,
        ["createUser"] = UsuariosEConfigActions.CreateUser,
        ["updateUserPermissions"] = UsuariosEConfigActions.UpdateUserPermissions,
        ["createCredentialRequest"] = UsuariosEConfigActions.CreateCredentialRequest,
        ["listCredentialRequests"] = UsuariosEConfigActions.ListCredentialRequests,
        ["resolveCredentialRequest"] = UsuariosEConfigActions.ResolveCredentialRequest,

        ["getSettings"] = UsuariosEConfigActions.GetSettings,
        ["updateSettings"] = UsuariosEConfigActions.UpdateSettings,
        ["getIntegration"] = UsuariosEConfigActions.GetIntegration,
        ["updateIntegration"] = UsuariosEConfigActions.UpdateIntegration,
        ["integrationHandshake"] = UsuariosEConfigActions.IntegrationHandshake,
        ["getMockDocument"] = UsuariosEConfigActions.GetMockDocument,
        ["importMockDocument"] = UsuariosEConfigActions.ImportMockDocument,

        ["lookupByCode"] = PrecosECatalogoActions.LookupByCode,
        ["seedPriceCatalog"] = PrecosECatalogoActions.SeedPriceCatalog,
        ["getPriceAnalysis"] = PrecosECatalogoActions.GetPriceAnalysis,
        ["applyPriceCorrections"] = PrecosECatalogoActions.ApplyPriceCorrections,
    };
}
