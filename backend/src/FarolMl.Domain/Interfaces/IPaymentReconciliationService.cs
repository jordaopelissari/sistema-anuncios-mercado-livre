namespace FarolMl.Domain.Interfaces;

public interface IPaymentReconciliationService
{
    Task<string> ReconcileAsync(
        MercadoPagoPaymentDto payment, CancellationToken ct = default);
}
