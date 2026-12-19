using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class LegacyLoginDto
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}
