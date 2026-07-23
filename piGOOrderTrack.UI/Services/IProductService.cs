using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IProductService
{
    Task<List<ProductListItemViewModel>> GetAllAsync();
    Task<ProductFormViewModel?> GetForEditAsync(int id);
    Task<ProductDetailsViewModel?> GetDetailsAsync(int id);
    Task<List<CategoryOptionViewModel>> GetCategoryOptionsAsync();
    Task CreateAsync(ProductFormViewModel model);
    Task<bool> UpdateAsync(ProductFormViewModel model);
    Task<bool> SoftDeleteAsync(int id);

    Task<bool> ReorderAsync(int categoryId, List<int> orderedIds);

    /// <summary>Toggles IsStarred; returns the new value or null if the product doesn't exist.</summary>
    Task<bool?> ToggleStarAsync(int id);
}
