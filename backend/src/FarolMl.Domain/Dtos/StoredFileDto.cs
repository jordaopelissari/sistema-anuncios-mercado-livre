namespace FarolMl.Domain;

public class StoredFileDto
{
    public string Key { get; set; } = "";
    public string MimeType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
