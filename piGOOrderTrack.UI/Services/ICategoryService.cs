using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface ICategoryService
{
    Task<List<CategoryViewModel>> GetAllAsync();
    Task<CategoryFormViewModel?> GetForEditAsync(int id);
    Task CreateAsync(CategoryFormViewModel model);
    Task<bool> UpdateAsync(CategoryFormViewModel model);
    Task<bool> SoftDeleteAsync(int id);
    Task<List<CategoryOptionViewModel>> GetActiveOptionsAsync();
    Task ReorderAsync(List<int> orderedIds);
}
