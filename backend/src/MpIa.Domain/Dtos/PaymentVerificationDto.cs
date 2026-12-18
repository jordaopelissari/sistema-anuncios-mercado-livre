using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record PaymentVerificationDto(bool Paid, string Email, string Plan);
