using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class ProductService : IProductService
{
    private readonly ApplicationDbContext _db;
    private readonly IStockService _stockService;

    private readonly IClock _clock;

    public ProductService(ApplicationDbContext db, IStockService stockService, IClock clock)
    {
        _db = db;
        _stockService = stockService;
        _clock = clock;
    }

    public async Task<List<ProductListItemViewModel>> GetAllAsync()
    {
        return await _db.Products
            .AsNoTracking()
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
            .Select(p => new ProductListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                CategoryName = p.Category.Name,
                CategoryId = p.CategoryId,
                TrackStock = p.TrackStock,
                StockQuantity = p.StockQuantity,
                IsStarred = p.IsStarred,
                DisplayOrder = p.DisplayOrder,
                Color = p.Color
            })
            .ToListAsync();
    }

    /// <summary>Persists a drag & drop ordering: DisplayOrder = index of the id in the posted list (one transaction).</summary>
    public async Task ReorderAsync(List<int> orderedIds)
    {
        var products = await _db.Products.Where(p => orderedIds.Contains(p.Id)).ToListAsync();
        var now = _clock.Now;
        for (var i = 0; i < orderedIds.Count; i++)
        {
            var product = products.FirstOrDefault(p => p.Id == orderedIds[i]);
            if (product is null) continue;
            product.DisplayOrder = i + 1;
            product.UpdatedAt = now;
        }
        await _db.SaveChangesAsync();
    }

    public async Task<bool?> ToggleStarAsync(int id)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
        if (product is null)
        {
            return null;
        }

        product.IsStarred = !product.IsStarred;
        product.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return product.IsStarred;
    }

    public async Task<ProductFormViewModel?> GetForEditAsync(int id)
    {
        var model = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductFormViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                CategoryId = p.CategoryId,
                TrackStock = p.TrackStock,
                InitialStockQuantity = p.StockQuantity,
                Color = p.Color
            })
            .FirstOrDefaultAsync();

        if (model is not null)
        {
            model.CategoryOptions = await GetCategoryOptionsAsync();
        }

        return model;
    }

    public async Task<ProductDetailsViewModel?> GetDetailsAsync(int id)
    {
        var model = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductDetailsViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                CategoryName = p.Category.Name,
                TrackStock = p.TrackStock,
                StockQuantity = p.StockQuantity
            })
            .FirstOrDefaultAsync();

        if (model is null)
        {
            return null;
        }

        if (model.TrackStock)
        {
            model.StockMovements = await _db.StockMovements
                .AsNoTracking()
                .Where(m => m.ProductId == id)
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new StockMovementViewModel
                {
                    CreatedAt = m.CreatedAt,
                    Reason = m.Reason,
                    ChangeQuantity = m.ChangeQuantity,
                    ResultingStock = m.ResultingStock,
                    Note = m.Note
                })
                .ToListAsync();
        }

        return model;
    }

    public async Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionViewModel { Id = c.Id, Name = c.Name })
            .ToListAsync();
    }

    public async Task CreateAsync(ProductFormViewModel model)
    {
        var now = _clock.Now;
        var maxOrder = await _db.Products.IgnoreQueryFilters().MaxAsync(p => (int?)p.DisplayOrder) ?? 0;
        var product = new Product
        {
            Name = model.Name.Trim(),
            Price = model.Price,
            CategoryId = model.CategoryId,
            TrackStock = model.TrackStock,
            Color = model.Color,
            DisplayOrder = maxOrder + 1,   // new products go to the end
            StockQuantity = 0,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        if (model.TrackStock)
        {
            await _stockService.SetInitialStockAsync(product.Id, model.InitialStockQuantity ?? 0);
        }
    }

    public async Task<bool> UpdateAsync(ProductFormViewModel model)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == model.Id);
        if (product is null)
        {
            return false;
        }

        var wasTracking = product.TrackStock;

        product.Name = model.Name.Trim();
        product.Price = model.Price;
        product.CategoryId = model.CategoryId;
        product.TrackStock = model.TrackStock;
        product.Color = model.Color;
        product.UpdatedAt = _clock.Now;

        await _db.SaveChangesAsync();

        if (!wasTracking && model.TrackStock)
        {
            await _stockService.SetInitialStockAsync(product.Id, model.InitialStockQuantity ?? 0);
        }

        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
        if (product is null)
        {
            return false;
        }

        product.IsDeleted = true;
        product.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }
}
