using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IStatisticsService
{
    /// <summary>
    /// Card-based summary for [fromUtc, toUtc): revenue (Active items by CreatedAt),
    /// collected payments (by PaidAt), uncollected = revenue - collected, and per-method breakdown.
    /// </summary>
    Task<StatsSummaryDto> GetSummaryAsync(DateTime fromUtc, DateTime toUtc);

    /// <summary>Product sales report for [fromUtc, toUtc): quantity + revenue per product (Active items by CreatedAt). Optional category filter.</summary>
    Task<List<ProductSalesRowDto>> GetProductSalesAsync(DateTime fromUtc, DateTime toUtc, int? categoryId = null);

    /// <summary>Cancelled items in [fromUtc, toUtc) by CancelledAt — separate report table, excluded from money stats.</summary>
    Task<List<CancelledItemRowDto>> GetCancelledItemsAsync(DateTime fromUtc, DateTime toUtc);

    /// <summary>Soft-deleted payments in [fromUtc, toUtc) by DeletedAt — separate report table, excluded from money stats.</summary>
    Task<List<DeletedPaymentRowDto>> GetDeletedPaymentsAsync(DateTime fromUtc, DateTime toUtc);

    /// <summary>Active (non-deleted) categories for the report filter.</summary>
    Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync();
}
