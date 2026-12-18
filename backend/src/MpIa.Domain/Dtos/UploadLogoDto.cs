using System.Text.Json.Serialization;

namespace MpIa.Domain;

public class UploadLogoDto
{
    public string DataBase64 { get; set; } = "";
    public string MimeType { get; set; } = "";
}
