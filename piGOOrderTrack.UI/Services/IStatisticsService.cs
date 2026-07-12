using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IStatisticsService
{
    /// <summary>
    /// Card-based summary for [from, to): revenue (Active items by CreatedAt),
    /// collected payments (by PaidAt), uncollected = revenue - collected, and per-method breakdown.
    /// </summary>
    Task<StatsSummaryDto> GetSummaryAsync(DateTime from, DateTime to);

    /// <summary>Product sales report for [from, to): quantity + revenue per product (Active items by CreatedAt). Optional category filter.</summary>
    Task<List<ProductSalesRowDto>> GetProductSalesAsync(DateTime from, DateTime to, int? categoryId = null);

    /// <summary>Cancelled items in [from, to) by CancelledAt — separate report table, excluded from money stats.</summary>
    Task<List<CancelledItemRowDto>> GetCancelledItemsAsync(DateTime from, DateTime to);

    /// <summary>Soft-deleted payments in [from, to) by DeletedAt — separate report table, excluded from money stats.</summary>
    Task<List<DeletedPaymentRowDto>> GetDeletedPaymentsAsync(DateTime from, DateTime to);

    /// <summary>Active (non-deleted) categories for the report filter.</summary>
    Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync();
}
