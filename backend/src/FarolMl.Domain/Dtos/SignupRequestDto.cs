using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class SignupRequestDto
{
    [StringLength(200)]
    public string CompanyName { get; set; } = "";
    [StringLength(200)]
    public string OwnerName { get; set; } = "";
    [StringLength(320)]
    public string Email { get; set; } = "";

    [StringLength(256)]
    public string Password { get; set; } = "";

    [StringLength(32)]
    public string Plan { get; set; } = "basic";

    [StringLength(32)]
    public string ConnectionMethod { get; set; } = "password";

    [StringLength(32)]
    public string SecondFactor { get; set; } = "none";

    [StringLength(4096)]
    public string TurnstileToken { get; set; } = "";
}
