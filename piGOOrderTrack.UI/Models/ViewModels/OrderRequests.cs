namespace piGOOrderTrack.UI.Models.ViewModels;

public class OpenOrderRequest
{
    public int TableId { get; set; }
    public string? Name { get; set; }
}

public class SetOrderNameRequest
{
    public int OrderId { get; set; }
    public string? Name { get; set; }
}

public class AddItemRequest
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class CancelItemRequest
{
    public int OrderItemId { get; set; }
    public string? Reason { get; set; }          // required, min 5 chars (§5.6)
}

public class AddPaymentRequest
{
    public int OrderId { get; set; }
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    // Mode (a): payment taken by SELECTING item units — amount must equal the
    // allocation sum; PaidQuantity is incremented per item. Empty/null = mode (b),
    // plain manual amount (no allocations, no PaidQuantity change).
    public List<PaymentAllocationDto>? Allocations { get; set; }
}

public class PaymentAllocationDto
{
    public int OrderItemId { get; set; }
    public int Quantity { get; set; }
}

public class RemovePaymentRequest
{
    public int PaymentId { get; set; }
    public string? Reason { get; set; }          // required, min 5 chars; payment is soft-deleted
}

public class TransferOrderRequest
{
    public int OrderId { get; set; }
    public int TargetTableId { get; set; }
}

public class CloseOrderRequest
{
    public int OrderId { get; set; }
}

public class SaveDraftRequest
{
    public int TableId { get; set; }
    public string? Name { get; set; }
    public List<DraftItemDto> Items { get; set; } = new();
}

public class DraftItemDto
{
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class ClosedOrderEditRequest
{
    public int OrderId { get; set; }
    public List<DraftItemDto>? AddItems { get; set; }
    public List<CancelItemDraftDto>? CancelItems { get; set; }
    public List<RemovePaymentDraftDto>? RemovePayments { get; set; }
    public List<ChangePaymentMethodDto>? ChangePaymentMethods { get; set; }
    public List<AddPaymentDraftDto>? AddPayments { get; set; }
}

public class CancelItemDraftDto
{
    public int OrderItemId { get; set; }
    public string? Reason { get; set; }          // required, min 5 chars
}

public class RemovePaymentDraftDto
{
    public int PaymentId { get; set; }
    public string? Reason { get; set; }          // required, min 5 chars
}

public class ChangePaymentMethodDto
{
    public int PaymentId { get; set; }
    public int PaymentMethodId { get; set; }
}

public class AddPaymentDraftDto
{
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public List<PaymentAllocationDto>? Allocations { get; set; }
}
