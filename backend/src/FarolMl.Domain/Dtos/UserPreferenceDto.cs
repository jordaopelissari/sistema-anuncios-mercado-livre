namespace FarolMl.Domain;

public class UserPreferenceDto
{
    public int Id { get; set; }
    public string CompanyId { get; set; } = "";
    public string Username { get; set; } = "";
    public string PreferenceKey { get; set; } = "";
    public string PreferenceValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
