namespace piGOOrderTrack.UI.Models.Entities;

public enum StockReason
{
    InitialStock = 0,
    OrderSale = 1,
    OrderCancelRestore = 2,
    ManualAdjustment = 3
}

public enum OrderStatus
{
    Open = 0,
    Closed = 1,
    Merged = 2
}

public enum OrderItemStatus
{
    Active = 0,
    Cancelled = 1
}

public enum TableShape
{
    Rectangle = 0,
    Circle = 1
}
