using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IFloorPlanService
{
    Task<FloorPlanDataDto> GetPlanAsync();
    Task SaveLayoutAsync(List<SaveLayoutItemDto> items);
    Task<FloorPlanTableDto> CreateTableOnPlanAsync(CreateTableOnPlanDto dto);
    Task<bool> DeleteTableAsync(int tableId);
}
