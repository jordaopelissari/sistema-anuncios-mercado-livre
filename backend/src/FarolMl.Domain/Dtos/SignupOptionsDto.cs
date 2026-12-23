namespace FarolMl.Domain;

public record SignupOptionsDto(
    bool GoogleSsoAvailable,
    bool PublicEnabled,
    bool EmailActivationAvailable,
    bool PaymentAvailable,
    bool PaymentCheckoutAvailable);
