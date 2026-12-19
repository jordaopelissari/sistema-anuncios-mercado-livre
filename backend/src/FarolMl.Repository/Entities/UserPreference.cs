namespace FarolMl.Repository.Entities;

public class UserPreference
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string PreferenceKey { get; set; } = "";
    public string PreferenceValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
