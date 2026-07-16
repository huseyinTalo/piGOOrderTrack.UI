namespace piGOOrderTrack.UI.Models.ViewModels;

public class PaymentMethodStatDto
{
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsDiscount { get; set; }   // "İndirim" system method: shown as its own row, NOT part of Collected
}

/// <summary>Card-based dashboard summary for a date/time window.</summary>
public class StatsSummaryDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public decimal Revenue { get; set; }            // sum of Active items' LineTotal in window (by OrderItem.CreatedAt)
    public decimal Collected { get; set; }          // sum of non-deleted, NON-DISCOUNT payments in window (by Payment.PaidAt)
    public decimal Discount { get; set; }           // sum of "İndirim" payments — its own card, never inside Collected
    public decimal Uncollected { get; set; }        // Revenue - Collected - Discount (= remaining of open orders)
    public List<PaymentMethodStatDto> PaymentMethodBreakdown { get; set; } = new();
}

/// <summary>One row of the product sales report.</summary>
public class ProductSalesRowDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}

/// <summary>Cancelled-items report row (NOT part of any money statistic).</summary>
public class CancelledItemRowDto
{
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CancelledAt { get; set; }
}

/// <summary>Deleted-payments report row (NOT part of any money statistic). No reason column — deleting a payment asks none.</summary>
public class DeletedPaymentRowDto
{
    public decimal Amount { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public DateTime DeletedAt { get; set; }
}
