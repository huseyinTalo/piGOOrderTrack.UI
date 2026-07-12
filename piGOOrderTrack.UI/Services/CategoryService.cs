using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class CategoryService : ICategoryService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public CategoryService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<List<CategoryViewModel>> GetAllAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryViewModel
            {
                Id = c.Id,
                Name = c.Name,
                ProductCount = c.Products.Count(p => !p.IsDeleted)
            })
            .ToListAsync();
    }

    public async Task<CategoryFormViewModel?> GetForEditAsync(int id)
    {
        return await _db.Categories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryFormViewModel { Id = c.Id, Name = c.Name })
            .FirstOrDefaultAsync();
    }

    public async Task CreateAsync(CategoryFormViewModel model)
    {
        var now = _clock.Now;
        var category = new Category
        {
            Name = model.Name.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(CategoryFormViewModel model)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == model.Id);
        if (category is null)
        {
            return false;
        }

        category.Name = model.Name.Trim();
        category.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id);
        if (category is null)
        {
            return false;
        }

        category.IsDeleted = true;
        category.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<List<CategoryOptionViewModel>> GetActiveOptionsAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name })
            .ToListAsync();
    }
}
