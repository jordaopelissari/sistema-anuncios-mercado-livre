using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UploadLogoDto
{
    public string DataBase64 { get; set; } = "";
    public string MimeType { get; set; } = "";
}
