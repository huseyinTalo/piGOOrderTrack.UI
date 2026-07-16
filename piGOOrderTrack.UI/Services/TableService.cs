using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class TableService : ITableService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public TableService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<List<TableListItemViewModel>> GetAllAsync()
    {
        return await _db.Tables
            .AsNoTracking()
            .OrderBy(t => t.Region.Name).ThenBy(t => t.Name)
            .Select(t => new TableListItemViewModel
            {
                Id = t.Id,
                Name = t.Name,
                RegionName = t.Region.Name,
                Seats = t.Seats
            })
            .ToListAsync();
    }

    public async Task<TableFormViewModel?> GetForEditAsync(int id)
    {
        var model = await _db.Tables
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new TableFormViewModel
            {
                Id = t.Id,
                Name = t.Name,
                RegionId = t.RegionId
            })
            .FirstOrDefaultAsync();

        if (model is not null)
        {
            model.RegionOptions = await GetRegionOptionsAsync();
        }

        return model;
    }

    public async Task<List<RegionOptionViewModel>> GetRegionOptionsAsync()
    {
        return await _db.Regions
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RegionOptionViewModel { Id = r.Id, Name = r.Name })
            .ToListAsync();
    }

    public async Task CreateAsync(TableFormViewModel model)
    {
        var now = _clock.Now;
        var table = new Table
        {
            Name = model.Name.Trim(),
            RegionId = model.RegionId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Tables.Add(table);
        await _db.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(TableFormViewModel model)
    {
        var table = await _db.Tables.FirstOrDefaultAsync(t => t.Id == model.Id);
        if (table is null)
        {
            return false;
        }

        table.Name = model.Name.Trim();
        table.RegionId = model.RegionId;
        table.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id)
    {
        var table = await _db.Tables.FirstOrDefaultAsync(t => t.Id == id);
        if (table is null)
        {
            return false;
        }

        table.IsDeleted = true;
        table.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }
}
