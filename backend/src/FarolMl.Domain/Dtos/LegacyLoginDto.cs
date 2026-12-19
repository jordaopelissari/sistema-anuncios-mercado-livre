using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public class LegacyLoginDto
{
    [StringLength(200)]
    public string Username { get; set; } = "";
    [StringLength(256)]
    public string Password { get; set; } = "";
}
