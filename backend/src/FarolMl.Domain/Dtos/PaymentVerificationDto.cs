using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record PaymentVerificationDto(bool Paid, string Email, string Plan);
