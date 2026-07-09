namespace piGOOrderTrack.UI.Models.ViewModels;

public class PaymentMethodStatDto
{
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

/// <summary>Card-based dashboard summary for a date/time window.</summary>
public class StatsSummaryDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public decimal Revenue { get; set; }            // sum of Active items' LineTotal in window (by OrderItem.CreatedAt)
    public decimal Collected { get; set; }          // sum of Payments in window (by Payment.PaidAt)
    public decimal Uncollected { get; set; }        // Revenue - Collected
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
