namespace FarolMl.Domain.Interfaces;

public interface IMercadoPagoGatewayService
{
    Task<MercadoPagoPreferenceDto> CreatePreferenceAsync(
        PaymentCheckoutDto checkout, CancellationToken ct = default);
    Task<MercadoPagoPaymentDto> GetPaymentAsync(
        string providerPaymentId, CancellationToken ct = default);
    Task<IReadOnlyList<MercadoPagoPaymentDto>>
        SearchPaymentsByExternalReferenceAsync(
            string externalReference, CancellationToken ct = default);
}
