namespace FarolMl.Repository.Entities;

public class ManagerAccessSession
{
    public Guid CompanyId { get; set; }
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
}
