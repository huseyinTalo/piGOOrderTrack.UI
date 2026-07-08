namespace piGOOrderTrack.UI.Models.ViewModels;

public class StatisticsFilterRequest
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public List<int>? Hours { get; set; }
    public List<int>? CategoryIds { get; set; }
}

public class RevenuePointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class ProductStatDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}

public class CategoryStatDto
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}

public class PaymentMethodStatDto
{
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class HeatmapCellDto
{
    public int DayOfWeek { get; set; }
    public int Hour { get; set; }
    public int Count { get; set; }
    public decimal Revenue { get; set; }
}

public class CancellationStatsDto
{
    public decimal TotalCancelledAmount { get; set; }
    public List<ProductStatDto> Products { get; set; } = new();
}

public class CategoryOptionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class DashboardDto
{
    public List<RevenuePointDto> RevenueOverTime { get; set; } = new();
    public List<ProductStatDto> TopProductsByQuantity { get; set; } = new();
    public List<ProductStatDto> TopProductsByRevenue { get; set; } = new();
    public List<CategoryStatDto> SalesByCategory { get; set; } = new();
    public List<PaymentMethodStatDto> PaymentMethodDistribution { get; set; } = new();
    public CancellationStatsDto Cancellations { get; set; } = new();
    public List<HeatmapCellDto> Heatmap { get; set; } = new();
}
