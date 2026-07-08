using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IFloorPlanService
{
    Task<FloorPlanDataDto> GetPlanAsync();
    Task SaveLayoutAsync(List<SaveLayoutItemDto> items);
    Task<FloorPlanTableDto> CreateTableOnPlanAsync(CreateTableOnPlanDto dto);
    Task<bool> DeleteTableAsync(int tableId);

    // Region management (surfaces through FloorPlan editor — replaces separate Regions CRUD)
    Task<FloorPlanRegionDto> CreateRegionAsync(CreateRegionDto dto);
    Task<bool> RenameRegionAsync(int regionId, string name);
    Task<bool> ResizeRegionAsync(int regionId, double gridWidth, double gridHeight);
    Task<bool> DeleteRegionAsync(int regionId);
}
