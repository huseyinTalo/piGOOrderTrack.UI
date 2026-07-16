namespace piGOOrderTrack.UI.Models.Entities;

public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public bool IsDeleted { get; set; }          // soft delete: kept for the deleted-payments report
    public DateTime? DeletedAt { get; set; }
    public string? DeleteReason { get; set; }    // required (min 5 chars) when deleting

    public Order Order { get; set; } = null!;
    public PaymentMethod PaymentMethod { get; set; } = null!;
    public ICollection<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
}
