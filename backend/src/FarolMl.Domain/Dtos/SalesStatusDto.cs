namespace FarolMl.Domain;

public record SalesStatusItemDto(
    string OrderId,
    string ShipmentId,
    string BuyerNickname,
    string ProductTitle,
    string MlItemId,
    string Sku,
    int Quantity,
    decimal UnitPrice,
    decimal TotalAmount,
    string OrderStatus,
    string ShipmentStatus,
    string ShipmentSubstatus,
    string Category,
    DateTime? DateCreated,
    DateTime? DateClosed);

public record SalesStatusSummaryDto(
    string Category,
    int TotalOrders,
    int TotalUnits,
    decimal TotalAmount);

public record SalesStatusFetchDto(
    IReadOnlyList<SalesStatusItemDto> Items,
    int TotalOrdersInPeriod,
    bool Truncated);

public record SalesStatusResponseDto(
    IReadOnlyList<SalesStatusItemDto> Items,
    IReadOnlyList<SalesStatusSummaryDto> Summary,
    int TotalOrders,
    int TotalUnits,
    decimal TotalAmount,
    int TotalOrdersInPeriod,
    bool Truncated,
    int PeriodDays,
    DateTime GeneratedAt,
    bool LocalIntegration);

public static class SalesStatusCategory
{
    public static string Of(
        string orderStatus, string shipmentStatus, string shipmentSubstatus)
    {
        var order = (orderStatus ?? "").Trim().ToLowerInvariant();
        var shipment = (shipmentStatus ?? "").Trim().ToLowerInvariant();
        var substatus = (shipmentSubstatus ?? "").Trim().ToLowerInvariant();
        if (order is "cancelled" or "canceled"
            || shipment is "cancelled" or "canceled")
            return "cancelled";
        if (substatus.Contains("return"))
            return "returned";
        if (shipment == "not_delivered")
            return "not_delivered";
        return order.Length > 0 ? order : "unknown";
    }
}
