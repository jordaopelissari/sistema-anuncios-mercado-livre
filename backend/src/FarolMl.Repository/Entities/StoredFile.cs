namespace FarolMl.Repository.Entities;

public class StoredFile
{
    public Guid Key { get; set; }
    public string MimeType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = "";
    public string ExternalUrl { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
