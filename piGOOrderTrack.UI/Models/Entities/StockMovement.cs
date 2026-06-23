namespace piGOOrderTrack.UI.Models.Entities;

public class StockMovement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int ChangeQuantity { get; set; }
    public StockReason Reason { get; set; }
    public int ResultingStock { get; set; }
    public int? RelatedOrderItemId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }

    public Product Product { get; set; } = null!;
    public OrderItem? RelatedOrderItem { get; set; }
}
