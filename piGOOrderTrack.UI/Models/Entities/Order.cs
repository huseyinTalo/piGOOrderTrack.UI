namespace piGOOrderTrack.UI.Models.Entities;

public class Order
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public int TableId { get; set; }
    public OrderStatus Status { get; set; }
    public int? MergedIntoOrderId { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime? LastEditedAt { get; set; }   // audit stamp for post-close back-office edits

    public Table Table { get; set; } = null!;
    public Order? MergedIntoOrder { get; set; }
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
