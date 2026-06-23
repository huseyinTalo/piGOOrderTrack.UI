using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IRegionService
{
    Task<List<RegionViewModel>> GetAllAsync();
    Task<RegionFormViewModel?> GetForEditAsync(int id);
    Task<List<RegionOptionViewModel>> GetActiveOptionsAsync();
    Task CreateAsync(RegionFormViewModel model);
    Task<bool> UpdateAsync(RegionFormViewModel model);
    Task<bool> SoftDeleteAsync(int id);
}
