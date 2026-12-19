namespace FarolMl.Domain;

public class StoredFileDto
{
    public Guid Key { get; set; }
    public string MimeType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = "";
    public string ExternalUrl { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
