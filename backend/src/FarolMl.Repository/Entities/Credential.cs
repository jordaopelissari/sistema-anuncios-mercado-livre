namespace FarolMl.Repository.Entities;

public class Credential
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string Role { get; set; } = "comum";
    public string PasswordHash { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
