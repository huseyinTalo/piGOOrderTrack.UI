using piGOOrderTrack.UI.Models.Entities;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class OrderDetailsDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public int TableId { get; set; }
    public string TableName { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
    public List<PaymentDto> Payments { get; set; } = new();
}

public class OrderItemDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPriceAtSale { get; set; }
    public decimal LineTotal { get; set; }
    public int PaidQuantity { get; set; }        // persisted unit-payment counter; remaining = Quantity - PaidQuantity
    public OrderItemStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PaymentDto
{
    public int Id { get; set; }
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public bool IsDiscount { get; set; }                 // PaymentMethod.IsSystem ("İndirim")
}

public class ProductPickerGroupDto
{
    public string GroupName { get; set; } = string.Empty;
    public string? Color { get; set; }           // category color (null for ★ Favoriler)
    public List<ProductPickerItemDto> Products { get; set; } = new();
}

public class ProductPickerItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool TrackStock { get; set; }
    public int StockQuantity { get; set; }
    public string? Color { get; set; }           // product color (falls back to category color client-side)
}

public class ClosedOrderListItemDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string TableName { get; set; } = string.Empty;
    public DateTime ClosedAt { get; set; }
    public DateTime? LastEditedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public List<string> PaymentMethods { get; set; } = new();
    public bool IsEditable { get; set; }
}

public class OrderServiceResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public OrderDetailsDto? Order { get; set; }

    public static OrderServiceResult Fail(string error) => new() { Success = false, Error = error };
    public static OrderServiceResult Ok(OrderDetailsDto order) => new() { Success = true, Order = order };
}
