using System.ComponentModel.DataAnnotations;

namespace FarolMl.Domain;

public class CreateCompanyRequestDto
{
    [StringLength(200)]
    public string CompanyName { get; set; } = "";

    [StringLength(200)]
    public string OwnerName { get; set; } = "";

    [StringLength(320)]
    public string Email { get; set; } = "";

    [StringLength(32)]
    public string Plan { get; set; } = "basic";

    [StringLength(128)]
    public string TemporaryPassword { get; set; } = "";
}
