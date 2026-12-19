using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record UserPermissionsDto(
    string Username,
    string Email,
    bool CreateAds,
    bool PublishAds,
    bool ChangePrice,
    bool EditIdentity,
    bool EditBanner,
    bool EditMargin,
    bool EditPhotoLimit,
    bool EditAiThreshold,
    bool ValidatePrice,
    bool ViewReports,
    bool AnswerQuestions,
    bool UseAnswerSuggestion,
    bool ConnectMercadoLivre,
    bool UseBarcodeLookup,
    bool UseCatalogDispute,
    bool UseAiPhoto,
    string ConnectionMethod,
    string SecondFactor);
