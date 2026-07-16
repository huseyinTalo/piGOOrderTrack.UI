using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Vml;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Controllers;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;
using Table = piGOOrderTrack.UI.Models.Entities.Table;

namespace piGOOrderTrack.UI.Services;

public class FloorPlanService : IFloorPlanService
{
    private readonly ApplicationDbContext _db;

    private const double DefaultTableWidth = 160;
    private const double DefaultTableHeight = 110;
    private const double MinTableWidth = 130;
    private const double MinTableHeight = 90;
    private const double DefaultRegionWidth = 600;
    private const double DefaultRegionHeight = 400;

    private readonly IClock _clock;

    public FloorPlanService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<FloorPlanDataDto> GetPlanAsync()
    {
        var regions = await _db.Regions
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new FloorPlanRegionDto
            {
                Id = r.Id,
                Name = r.Name,
                GridWidth = r.GridWidth,
                GridHeight = r.GridHeight
            })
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
        //TODO: this next commented section caused an error evaluate the solution : System.ArgumentException

        //        HResult = 0x80070057

        //Message = An item with the same key has already been added.Key: 2

        //Source = System.Private.CoreLib

        //StackTrace:

        //        at System.ThrowHelper.ThrowAddingDuplicateWithKeyArgumentException[T](T key)

        //at System.Collections.Generic.Dictionary2.TryInsert(TKey key, TValue value, InsertionBehavior behavior) at System.Collections.Generic.Dictionary2.Add(TKey key, TValue value)

        //at Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.< ToDictionaryAsync > d__1023.MoveNext() at Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.< ToDictionaryAsync > d__1023.MoveNext()

        //at piGOOrderTrack.UI.Services.FloorPlanService.< GetPlanAsync > d__9.MoveNext() in C: \Users\79153\Desktop\True Path\GITHUB\piGO6\piGOOrderTrack.UI\piGOOrderTrack.UI\Services\FloorPlanService.cs:line 60

        //at piGOOrderTrack.UI.Controllers.FloorPlanController.< Data > d__5.MoveNext() in C: \Users\79153\Desktop\True Path\GITHUB\piGO6\piGOOrderTrack.UI\piGOOrderTrack.UI\Controllers\FloorPlanController.cs:line 34

        //at Microsoft.AspNetCore.Mvc.Infrastructure.ActionMethodExecutor.TaskOfIActionResultExecutor.< Execute > d__0.MoveNext()

        //at Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker.<< InvokeActionMethodAsync > g__Awaited | 12_0 > d.MoveNext()

        //at Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker.<< InvokeNextActionFilterAsync > g__Awaited | 10_0 > d.MoveNext() var occupancyMap = await _db.Orders

        //    .AsNoTracking()

        //    .Where(o => o.Status == OrderStatus.Open)

        //    .Select(o => new { o.TableId, o.Id, o.OpenedAt, o.Name })

        //    .ToDictionaryAsync(o => o.TableId, o => new { o.Id, o.OpenedAt, o.Name });

        //error causing session begins
        //var occupancyMap = await _db.Orders
        //    .AsNoTracking()
        //    .Where(o => o.Status == OrderStatus.Open)
        //    .Select(o => new { o.TableId, o.Id, o.OpenedAt, o.Name })
        //    .ToDictionaryAsync(o => o.TableId, o => new { o.Id, o.OpenedAt, o.Name });
        //error causing session ends

        //solution to error beginning
        var occupancyMap = await _db.Orders
    .AsNoTracking()
    .Where(o => o.Status == OrderStatus.Open)
    .GroupBy(o => o.TableId)
    .Select(g => g.OrderByDescending(o => o.OpenedAt).First()) // Get newest order per table
    .ToDictionaryAsync(o => o.TableId, o => new { o.Id, o.OpenedAt, o.Name });
        //solution to error end

        foreach (var t in tables)
        {
            if (occupancyMap.TryGetValue(t.Id, out var open))
            {
                t.IsOccupied = true;
                t.OpenOrderId = open.Id;
                t.OpenedAt = open.OpenedAt;
                t.OpenOrderName = string.IsNullOrWhiteSpace(open.Name) ? null : open.Name;
            }
        }

        return new FloorPlanDataDto { Regions = regions, Tables = tables };
    }

    public async Task SaveLayoutAsync(List<SaveLayoutItemDto> items)
    {
        var ids = items.Select(i => i.TableId).ToList();
        var tables = await _db.Tables.Where(t => ids.Contains(t.Id)).ToListAsync();

        // Load region sizes for bounds clamping
        var regionIds = items.Where(i => i.RegionId.HasValue).Select(i => i.RegionId!.Value)
            .Concat(tables.Select(t => t.RegionId))
            .Distinct().ToList();
        var regionSizes = await _db.Regions
            .IgnoreQueryFilters()
            .Where(r => regionIds.Contains(r.Id))
            .Select(r => new { r.Id, r.GridWidth, r.GridHeight })
            .ToDictionaryAsync(r => r.Id);

        foreach (var item in items)
        {
            var table = tables.FirstOrDefault(t => t.Id == item.TableId);
            if (table is null) continue;

            if (item.RegionId.HasValue)
                table.RegionId = item.RegionId.Value;

            var gw = regionSizes.TryGetValue(table.RegionId, out var rs) ? rs.GridWidth : DefaultRegionWidth;
            var gh = rs is not null ? rs.GridHeight : DefaultRegionHeight;

            table.PosX = Clamp(item.PosX, 0, Math.Max(0, gw - item.Width));
            table.PosY = Clamp(item.PosY, 0, Math.Max(0, gh - item.Height));
            table.Width = Clamp(item.Width, MinTableWidth, gw);
            table.Height = Clamp(item.Height, MinTableHeight, gh);
            table.Rotation = item.Rotation;
            table.Shape = item.Shape;
            table.Seats = item.Seats;
            table.UpdatedAt = _clock.Now;
        }

        await _db.SaveChangesAsync();
    }

    public async Task<FloorPlanTableDto> CreateTableOnPlanAsync(CreateTableOnPlanDto dto)
    {
        var now = _clock.Now;
        var table = new Table
        {
            Name = dto.Name.Trim(),
            RegionId = dto.RegionId,
            PosX = dto.PosX,
            PosY = dto.PosY,
            Width = Math.Max(MinTableWidth, dto.Width > 0 ? dto.Width : DefaultTableWidth),
            Height = Math.Max(MinTableHeight, dto.Height > 0 ? dto.Height : DefaultTableHeight),
            Shape = dto.Shape,
            Seats = dto.Seats,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Tables.Add(table);
        await _db.SaveChangesAsync();

        var region = await _db.Regions.AsNoTracking()
            .Where(r => r.Id == dto.RegionId)
            .Select(r => new { r.Name })
            .FirstOrDefaultAsync();

        return new FloorPlanTableDto
        {
            Id = table.Id,
            Name = table.Name,
            RegionId = table.RegionId,
            RegionName = region?.Name ?? string.Empty,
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
        if (table is null) return false;

        table.IsDeleted = true;
        table.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    // ─── Region management ────────────────────────────────────────────────────

    public async Task<FloorPlanRegionDto> CreateRegionAsync(CreateRegionDto dto)
    {
        var now = _clock.Now;
        var region = new Region
        {
            Name = dto.Name.Trim(),
            GridWidth = dto.GridWidth > 0 ? dto.GridWidth : DefaultRegionWidth,
            GridHeight = dto.GridHeight > 0 ? dto.GridHeight : DefaultRegionHeight,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Regions.Add(region);
        await _db.SaveChangesAsync();

        return new FloorPlanRegionDto
        {
            Id = region.Id,
            Name = region.Name,
            GridWidth = region.GridWidth,
            GridHeight = region.GridHeight
        };
    }

    public async Task<bool> RenameRegionAsync(int regionId, string name)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == regionId);
        if (region is null) return false;

        region.Name = name.Trim();
        region.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ResizeRegionAsync(int regionId, double gridWidth, double gridHeight)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == regionId);
        if (region is null) return false;

        region.GridWidth = Math.Max(200, gridWidth);
        region.GridHeight = Math.Max(150, gridHeight);
        region.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteRegionAsync(int regionId)
    {
        var hasActiveTables = await _db.Tables.AnyAsync(t => t.RegionId == regionId);
        if (hasActiveTables)
            return false; // service signals caller: delete tables first

        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == regionId);
        if (region is null) return false;

        region.IsDeleted = true;
        region.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    private static double Clamp(double value, double min, double max)
        => Math.Max(min, Math.Min(max, value));
}
