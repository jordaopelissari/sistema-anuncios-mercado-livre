namespace FarolMl.Repository.Entities;

public class PaymentCheckout
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";
    public string Plan { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "BRL";
    public string ExternalReference { get; set; } = "";
    public string PreferenceId { get; set; } = "";
    public string InitPoint { get; set; } = "";
    public string Status { get; set; } = "pending";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
