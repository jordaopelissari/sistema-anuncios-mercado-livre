namespace FarolMl.Domain;

public record DispatchTodayItemDto(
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
    DateTime? HandlingDeadline,
    bool Overdue,
    DateTime? DateClosed,
    string PackId = "",
    long BuyerId = 0);

public record DispatchTodayResponseDto(
    IReadOnlyList<DispatchTodayItemDto> Items,
    int TotalOrders,
    int TotalUnits,
    decimal TotalAmount,
    string Date,
    DateTime GeneratedAt,
    bool LocalIntegration);
