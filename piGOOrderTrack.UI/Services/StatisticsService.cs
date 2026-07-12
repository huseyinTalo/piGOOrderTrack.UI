using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class StatisticsService : IStatisticsService
{
    private readonly ApplicationDbContext _db;

    public StatisticsService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<StatsSummaryDto> GetSummaryAsync(DateTime fromUtc, DateTime toUtc)
    {
        var revenue = await _db.OrderItems
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.Status == OrderItemStatus.Active && i.CreatedAt >= fromUtc && i.CreatedAt < toUtc)
            .SumAsync(i => (decimal?)(i.Quantity * i.UnitPriceAtSale)) ?? 0m;

        // IgnoreQueryFilters keeps soft-deleted METHODS visible in history, so the
        // deleted-payment and discount rules must be re-applied explicitly:
        //   !p.IsDeleted   → deleted payments never count (they only appear in their own report)
        //   IsSystem       → "İndirim" is its own bucket, never part of Collected
        var paymentBreakdown = await _db.Payments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.PaidAt >= fromUtc && p.PaidAt < toUtc)
            .GroupBy(p => new { p.PaymentMethodId, p.PaymentMethod.Name, p.PaymentMethod.IsSystem })
            .Select(g => new PaymentMethodStatDto
            {
                PaymentMethodId = g.Key.PaymentMethodId,
                PaymentMethodName = g.Key.Name,
                IsDiscount = g.Key.IsSystem,
                Amount = g.Sum(p => p.Amount)
            })
            .OrderByDescending(p => p.Amount)
            .ToListAsync();

        var collected = paymentBreakdown.Where(p => !p.IsDiscount).Sum(p => p.Amount);
        var discount = paymentBreakdown.Where(p => p.IsDiscount).Sum(p => p.Amount);

        return new StatsSummaryDto
        {
            From = fromUtc,
            To = toUtc,
            Revenue = revenue,
            Collected = collected,
            Discount = discount,
            Uncollected = revenue - collected - discount,
            PaymentMethodBreakdown = paymentBreakdown
        };
    }

    public async Task<List<ProductSalesRowDto>> GetProductSalesAsync(DateTime fromUtc, DateTime toUtc, int? categoryId = null)
    {
        // Main report counts only CLOSED orders' Active items — a closed order's
        // products are by definition fully paid (§5.5).
        var query = _db.OrderItems
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.Status == OrderItemStatus.Active
                        && i.Order.Status == OrderStatus.Closed
                        && i.CreatedAt >= fromUtc && i.CreatedAt < toUtc);

        if (categoryId is not null)
        {
            query = query.Where(i => i.Product.CategoryId == categoryId);
        }

        return await query
            .GroupBy(i => new { i.ProductId, ProductName = i.Product.Name, CategoryName = i.Product.Category.Name })
            .Select(g => new ProductSalesRowDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.ProductName,
                CategoryName = g.Key.CategoryName,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
            })
            .OrderByDescending(r => r.Revenue)
            .ToListAsync();
    }

    public async Task<List<CancelledItemRowDto>> GetCancelledItemsAsync(DateTime fromUtc, DateTime toUtc)
    {
        return await _db.OrderItems
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.Status == OrderItemStatus.Cancelled
                        && i.CancelledAt >= fromUtc && i.CancelledAt < toUtc)
            .OrderByDescending(i => i.CancelledAt)
            .Select(i => new CancelledItemRowDto
            {
                ProductName = i.Product.Name,
                Quantity = i.Quantity,
                Amount = i.Quantity * i.UnitPriceAtSale,
                CancelReason = i.CancelReason,
                CancelledAt = i.CancelledAt!.Value
            })
            .ToListAsync();
    }

    public async Task<List<DeletedPaymentRowDto>> GetDeletedPaymentsAsync(DateTime fromUtc, DateTime toUtc)
    {
        return await _db.Payments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => p.IsDeleted && p.DeletedAt >= fromUtc && p.DeletedAt < toUtc)
            .OrderByDescending(p => p.DeletedAt)
            .Select(p => new DeletedPaymentRowDto
            {
                Amount = p.Amount,
                PaymentMethodName = p.PaymentMethod.Name,
                DeleteReason = p.DeleteReason,
                DeletedAt = p.DeletedAt!.Value
            })
            .ToListAsync();
    }

    public async Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name })
            .ToListAsync();
    }
}
