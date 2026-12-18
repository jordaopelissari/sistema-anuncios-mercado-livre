namespace FarolMl.Repository.Entities;

public class MlConnection
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public long MlUserId { get; set; }
    public string Nickname { get; set; } = "";
    public string Scopes { get; set; } = "";
    public string Status { get; set; } = "connected";
    public string RefreshTokenEncrypted { get; set; } = "";
    public string ConnectedBy { get; set; } = "";
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSyncAt { get; set; }
    public string LastError { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
