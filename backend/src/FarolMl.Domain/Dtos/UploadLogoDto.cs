using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class UploadLogoDto
{
    [StringLength(12000000)]
    public string DataBase64 { get; set; } = "";
    [StringLength(128)]
    public string MimeType { get; set; } = "";
}
