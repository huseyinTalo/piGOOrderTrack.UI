using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class FloorPlanService : IFloorPlanService
{
    private readonly ApplicationDbContext _db;

    // Logical plan dimensions
    private const double PlanWidth = 1200;
    private const double PlanHeight = 800;
    private const double DefaultTableSize = 80;
    private const double GridSpacing = 100; // spacing between auto-laid-out tables

    public FloorPlanService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<FloorPlanDataDto> GetPlanAsync()
    {
        var regions = await _db.Regions
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new FloorPlanRegionDto { Id = r.Id, Name = r.Name })
            .ToListAsync();

        var tables = await _db.Tables
            .AsNoTracking()
            .OrderBy(t => t.Region.Name).ThenBy(t => t.Name)
            .Select(t => new FloorPlanTableDto
            {
                Id = t.Id,
                Name = t.Name,
                RegionId = t.RegionId,
                RegionName = t.Region.Name,
                PosX = t.PosX,
                PosY = t.PosY,
                Width = t.Width,
                Height = t.Height,
                Rotation = t.Rotation,
                Shape = t.Shape,
                Seats = t.Seats
            })
            .ToListAsync();

        // Derive live occupancy from open orders
        var occupiedTableIds = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Status == OrderStatus.Open)
            .Select(o => new { o.TableId, o.Id })
            .ToListAsync();

        var occupancyMap = occupiedTableIds.ToDictionary(o => o.TableId, o => o.Id);

        foreach (var t in tables)
        {
            if (occupancyMap.TryGetValue(t.Id, out var orderId))
            {
                t.IsOccupied = true;
                t.OpenOrderId = orderId;
            }
        }

        return new FloorPlanDataDto { Regions = regions, Tables = tables };
    }

    public async Task SaveLayoutAsync(List<SaveLayoutItemDto> items)
    {
        var ids = items.Select(i => i.TableId).ToList();
        var tables = await _db.Tables
            .Where(t => ids.Contains(t.Id))
            .ToListAsync();

        foreach (var item in items)
        {
            var table = tables.FirstOrDefault(t => t.Id == item.TableId);
            if (table is null)
            {
                continue;
            }

            table.PosX = Clamp(item.PosX, 0, PlanWidth - 10);
            table.PosY = Clamp(item.PosY, 0, PlanHeight - 10);
            table.Width = Math.Max(40, item.Width);
            table.Height = Math.Max(40, item.Height);
            table.Rotation = item.Rotation;
            table.Shape = item.Shape;
            table.Seats = item.Seats;

            if (item.RegionId.HasValue)
            {
                table.RegionId = item.RegionId.Value;
            }

            table.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
    }

    public async Task<FloorPlanTableDto> CreateTableOnPlanAsync(CreateTableOnPlanDto dto)
    {
        var now = DateTime.UtcNow;
        var table = new Table
        {
            Name = dto.Name.Trim(),
            RegionId = dto.RegionId,
            PosX = dto.PosX,
            PosY = dto.PosY,
            Width = dto.Width > 0 ? dto.Width : DefaultTableSize,
            Height = dto.Height > 0 ? dto.Height : DefaultTableSize,
            Shape = dto.Shape,
            Seats = dto.Seats,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Tables.Add(table);
        await _db.SaveChangesAsync();

        var regionName = await _db.Regions
            .AsNoTracking()
            .Where(r => r.Id == dto.RegionId)
            .Select(r => r.Name)
            .FirstOrDefaultAsync() ?? string.Empty;

        return new FloorPlanTableDto
        {
            Id = table.Id,
            Name = table.Name,
            RegionId = table.RegionId,
            RegionName = regionName,
            PosX = table.PosX,
            PosY = table.PosY,
            Width = table.Width,
            Height = table.Height,
            Rotation = table.Rotation,
            Shape = table.Shape,
            Seats = table.Seats
        };
    }

    public async Task<bool> DeleteTableAsync(int tableId)
    {
        var table = await _db.Tables.FirstOrDefaultAsync(t => t.Id == tableId);
        if (table is null)
        {
            return false;
        }

        table.IsDeleted = true;
        table.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    // Called once by a migration-seeding step or on first plan load to
    // auto-arrange pre-existing tables that all sit at (0,0).
    public static void AutoLayout(IEnumerable<Table> tables)
    {
        const int cols = 10;
        int idx = 0;
        foreach (var t in tables)
        {
            if (t.PosX == 0 && t.PosY == 0 && idx > 0)
            {
                t.PosX = (idx % cols) * GridSpacing + 20;
                t.PosY = (idx / cols) * GridSpacing + 20;
            }
            else if (idx == 0)
            {
                t.PosX = 20;
                t.PosY = 20;
            }
            idx++;
        }
    }

    private static double Clamp(double value, double min, double max)
        => Math.Max(min, Math.Min(max, value));
}
