namespace piGOOrderTrack.UI.Models.Entities;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPriceAtSale { get; set; }
    public OrderItemStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }   // required (min 5 chars) when cancelling

    public Order Order { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
