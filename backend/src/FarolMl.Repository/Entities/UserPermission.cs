namespace FarolMl.Repository.Entities;

public class UserPermission
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";

    public bool CanCreateAds { get; set; }
    public bool CanPublishAds { get; set; }
    public bool CanChangePrice { get; set; }
    public bool CanEditIdentity { get; set; }
    public bool CanEditBanner { get; set; }
    public bool CanEditMargin { get; set; }
    public bool CanEditPhotoLimit { get; set; }
    public bool CanEditAiIndex { get; set; }
    public bool CanValidatePrice { get; set; }
    public bool CanViewReports { get; set; }
    public bool CanAnswerQuestions { get; set; }
    public bool CanUseAnswerSuggestion { get; set; }

    public bool CanConnectMercadoLivre { get; set; }

    public bool CanUseBarcodeLookup { get; set; }

    public bool CanUseCatalogDispute { get; set; }

    public bool CanUseAiPhoto { get; set; }

    public string ConnectionMethod { get; set; } = "password";

    public string SecondFactor { get; set; } = "none";

    public DateTime? UpdatedAt { get; set; }
}
