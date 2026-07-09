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

        var paymentBreakdown = await _db.Payments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtc)
            .GroupBy(p => new { p.PaymentMethodId, p.PaymentMethod.Name })
            .Select(g => new PaymentMethodStatDto
            {
                PaymentMethodId = g.Key.PaymentMethodId,
                PaymentMethodName = g.Key.Name,
                Amount = g.Sum(p => p.Amount)
            })
            .OrderByDescending(p => p.Amount)
            .ToListAsync();

        var collected = paymentBreakdown.Sum(p => p.Amount);

        return new StatsSummaryDto
        {
            From = fromUtc,
            To = toUtc,
            Revenue = revenue,
            Collected = collected,
            Uncollected = revenue - collected,
            PaymentMethodBreakdown = paymentBreakdown
        };
    }

    public async Task<List<ProductSalesRowDto>> GetProductSalesAsync(DateTime fromUtc, DateTime toUtc, int? categoryId = null)
    {
        var query = _db.OrderItems
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.Status == OrderItemStatus.Active && i.CreatedAt >= fromUtc && i.CreatedAt < toUtc);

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

    public async Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name })
            .ToListAsync();
    }
}
