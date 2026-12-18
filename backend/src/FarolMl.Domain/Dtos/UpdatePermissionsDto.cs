using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UpdatePermissionsDto
{
    public bool? CreateAds { get; set; }
    public bool? PublishAds { get; set; }
    public bool? ChangePrice { get; set; }
    public bool? EditIdentity { get; set; }
    public bool? EditBanner { get; set; }
    public bool? EditMargin { get; set; }
    public bool? EditPhotoLimit { get; set; }
    public bool? EditAiThreshold { get; set; }
    public bool? ValidatePrice { get; set; }
    public bool? ViewReports { get; set; }
    public bool? AnswerQuestions { get; set; }
    public bool? UseAnswerSuggestion { get; set; }
    public bool? ConnectMercadoLivre { get; set; }
    public bool? UseBarcodeLookup { get; set; }
    public bool? UseCatalogDispute { get; set; }
    public bool? UseAiPhoto { get; set; }
}
