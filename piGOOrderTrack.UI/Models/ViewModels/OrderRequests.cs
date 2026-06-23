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
}

public class AddPaymentRequest
{
    public int OrderId { get; set; }
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
}

public class RemovePaymentRequest
{
    public int PaymentId { get; set; }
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
