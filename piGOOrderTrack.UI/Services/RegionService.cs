using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class RegionService : IRegionService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public RegionService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<List<RegionViewModel>> GetAllAsync()
    {
        return await _db.Regions
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RegionViewModel
            {
                Id = r.Id,
                Name = r.Name,
                TableCount = r.Tables.Count(t => !t.IsDeleted)
            })
            .ToListAsync();
    }

    public async Task<RegionFormViewModel?> GetForEditAsync(int id)
    {
        return await _db.Regions
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RegionFormViewModel { Id = r.Id, Name = r.Name })
            .FirstOrDefaultAsync();
    }

    public async Task<List<RegionOptionViewModel>> GetActiveOptionsAsync()
    {
        return await _db.Regions
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RegionOptionViewModel { Id = r.Id, Name = r.Name })
            .ToListAsync();
    }

    public async Task CreateAsync(RegionFormViewModel model)
    {
        var now = _clock.Now;
        var region = new Region
        {
            Name = model.Name.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Regions.Add(region);
        await _db.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(RegionFormViewModel model)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == model.Id);
        if (region is null)
        {
            return false;
        }

        region.Name = model.Name.Trim();
        region.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id)
    {
        var region = await _db.Regions.FirstOrDefaultAsync(r => r.Id == id);
        if (region is null)
        {
            return false;
        }

        region.IsDeleted = true;
        region.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }
}
