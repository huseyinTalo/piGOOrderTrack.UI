using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;

namespace piGOOrderTrack.UI.Services;

public class StockService : IStockService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public StockService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task SetInitialStockAsync(int productId, int quantity)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null)
        {
            return;
        }

        product.StockQuantity = quantity;

        _db.StockMovements.Add(new StockMovement
        {
            ProductId = productId,
            ChangeQuantity = quantity,
            Reason = StockReason.InitialStock,
            ResultingStock = quantity,
            CreatedAt = _clock.Now
        });

        await _db.SaveChangesAsync();
    }

    public async Task<bool> AdjustStockAsync(int productId, int delta, string? note)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null || !product.TrackStock)
        {
            return false;
        }

        var newStock = product.StockQuantity + delta;
        if (newStock < 0)
        {
            return false;
        }

        product.StockQuantity = newStock;

        _db.StockMovements.Add(new StockMovement
        {
            ProductId = productId,
            ChangeQuantity = delta,
            Reason = StockReason.ManualAdjustment,
            ResultingStock = newStock,
            Note = note,
            CreatedAt = _clock.Now
        });

        await _db.SaveChangesAsync();
        return true;
    }
}
