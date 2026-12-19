using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class SignupRequestDto
{
    public string CompanyName { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string Email { get; set; } = "";

    public string Password { get; set; } = "";

    public string Plan { get; set; } = "basic";

    public string ConnectionMethod { get; set; } = "password";

    public string SecondFactor { get; set; } = "none";

    public string TurnstileToken { get; set; } = "";
}
