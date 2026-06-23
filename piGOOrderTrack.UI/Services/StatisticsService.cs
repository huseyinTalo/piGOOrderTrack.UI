using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;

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
}
