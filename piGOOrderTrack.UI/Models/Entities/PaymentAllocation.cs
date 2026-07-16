namespace piGOOrderTrack.UI.Models.Entities;

/// <summary>
/// Records how many UNITS of which order item a payment covered (item-quantity
/// payment tracking). Written only when a payment is taken "by selecting items";
/// manual-amount payments create no allocations. Required so deleting the payment
/// can REFUND the exact unit counts back to OrderItem.PaidQuantity.
/// </summary>
public class PaymentAllocation
{
    public int Id { get; set; }
    public int PaymentId { get; set; }
    public int OrderItemId { get; set; }
    public int Quantity { get; set; }            // > 0

    public Payment Payment { get; set; } = null!;
    public OrderItem OrderItem { get; set; } = null!;
}
