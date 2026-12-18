namespace FarolMl.Repository.Entities;

public class CredentialRequest
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Type { get; set; } = "senha";
    public string NewUsername { get; set; } = "";
    public string Status { get; set; } = "aguardando_aprovacao";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
