using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface ITableService
{
    Task<List<TableListItemViewModel>> GetAllAsync();
    Task<TableFormViewModel?> GetForEditAsync(int id);
    Task<List<RegionOptionViewModel>> GetRegionOptionsAsync();
    Task CreateAsync(TableFormViewModel model);
    Task<bool> UpdateAsync(TableFormViewModel model);
    Task<bool> SoftDeleteAsync(int id);
}
