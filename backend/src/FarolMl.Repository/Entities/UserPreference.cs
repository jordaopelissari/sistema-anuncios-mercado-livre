namespace FarolMl.Repository.Entities;

public class UserPreference
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Username { get; set; } = "";
    public string PreferenceKey { get; set; } = "";
    public string PreferenceValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
