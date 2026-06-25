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

    public async Task<List<int>> GetTopProductIdsAsync(int count)
    {
        return await _db.OrderItems
            .AsNoTracking()
            .Where(i => i.Status == OrderItemStatus.Active && !i.Product.IsDeleted)
            .GroupBy(i => i.ProductId)
            .OrderByDescending(g => g.Sum(i => i.Quantity))
            .Select(g => g.Key)
            .Take(count)
            .ToListAsync();
    }

    public async Task<List<CategoryOptionDto>> GetCategoryOptionsAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionDto { Id = c.Id, Name = c.Name })
            .ToListAsync();
    }

    public async Task<DashboardDto> GetDashboardAsync(StatisticsFilterRequest filter)
    {
        var from = filter.From ?? DateTime.Today.AddDays(-29);
        var to = (filter.To ?? DateTime.Today).Date.AddDays(1).AddTicks(-1);

        var itemsQuery = _db.OrderItems
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.CreatedAt >= from && i.CreatedAt <= to);

        if (filter.Hours is { Count: > 0 })
        {
            itemsQuery = itemsQuery.Where(i => filter.Hours.Contains(i.CreatedAt.Hour));
        }

        if (filter.CategoryIds is { Count: > 0 })
        {
            itemsQuery = itemsQuery.Where(i => filter.CategoryIds.Contains(i.Product.CategoryId));
        }

        var activeItemsQuery = itemsQuery.Where(i => i.Status == OrderItemStatus.Active);
        var cancelledItemsQuery = itemsQuery.Where(i => i.Status == OrderItemStatus.Cancelled);

        var revenueByDay = await activeItemsQuery
            .GroupBy(i => i.CreatedAt.Date)
            .Select(g => new { Date = g.Key, Amount = g.Sum(i => i.Quantity * i.UnitPriceAtSale) })
            .OrderBy(g => g.Date)
            .ToListAsync();

        var topByQuantity = await activeItemsQuery
            .GroupBy(i => new { i.ProductId, i.Product.Name })
            .Select(g => new ProductStatDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
            })
            .OrderByDescending(p => p.Quantity)
            .Take(10)
            .ToListAsync();

        var topByRevenue = await activeItemsQuery
            .GroupBy(i => new { i.ProductId, i.Product.Name })
            .Select(g => new ProductStatDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
            })
            .OrderByDescending(p => p.Revenue)
            .Take(10)
            .ToListAsync();

        var salesByCategory = await activeItemsQuery
            .GroupBy(i => new { i.Product.CategoryId, i.Product.Category.Name })
            .Select(g => new CategoryStatDto
            {
                CategoryId = g.Key.CategoryId,
                CategoryName = g.Key.Name,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
            })
            .OrderByDescending(c => c.Revenue)
            .ToListAsync();

        var raw = await activeItemsQuery
    .GroupBy(i => new { i.CreatedAt.Year, i.CreatedAt.Month, i.CreatedAt.Day, i.CreatedAt.Hour })
    .Select(g => new
    {
        g.Key.Year,
        g.Key.Month,
        g.Key.Day,
        g.Key.Hour,
        Count = g.Count(),
        Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
    })
    .ToListAsync();

        var heatmap = raw
            .GroupBy(x => new
            {
                Day = new DateTime(x.Year, x.Month, x.Day).DayOfWeek,  // enum olarak, bellekte sorunsuz
                x.Hour
            })
            .Select(g => new HeatmapCellDto
            {
                DayOfWeek = (int)g.Key.Day,   // DTO alanı DayOfWeek tipinde olabilir
                Hour = g.Key.Hour,
                Count = g.Sum(x => x.Count),
                Revenue = g.Sum(x => x.Revenue)
            })
            .ToList();

        var cancelledTotal = await cancelledItemsQuery
            .SumAsync(i => (decimal?)(i.Quantity * i.UnitPriceAtSale)) ?? 0m;

        var cancelledProducts = await cancelledItemsQuery
            .GroupBy(i => new { i.ProductId, i.Product.Name })
            .Select(g => new ProductStatDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.Quantity * i.UnitPriceAtSale)
            })
            .OrderByDescending(p => p.Revenue)
            .ToListAsync();

        var paymentsQuery = _db.Payments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => p.PaidAt >= from && p.PaidAt <= to);

        var paymentDistribution = await paymentsQuery
            .GroupBy(p => new { p.PaymentMethodId, p.PaymentMethod.Name })
            .Select(g => new PaymentMethodStatDto
            {
                PaymentMethodId = g.Key.PaymentMethodId,
                PaymentMethodName = g.Key.Name,
                Amount = g.Sum(p => p.Amount)
            })
            .OrderByDescending(p => p.Amount)
            .ToListAsync();

        return new DashboardDto
        {
            RevenueOverTime = revenueByDay
                .Select(r => new RevenuePointDto { Label = r.Date.ToString("dd.MM.yyyy"), Amount = r.Amount })
                .ToList(),
            TopProductsByQuantity = topByQuantity,
            TopProductsByRevenue = topByRevenue,
            SalesByCategory = salesByCategory,
            PaymentMethodDistribution = paymentDistribution,
            Cancellations = new CancellationStatsDto
            {
                TotalCancelledAmount = cancelledTotal,
                Products = cancelledProducts
            },
            Heatmap = heatmap
        };
    }
}
