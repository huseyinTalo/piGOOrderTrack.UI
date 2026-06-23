using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IStatisticsService
{
    /// <summary>
    /// Top-selling product ids by total Active OrderItem quantity (all-time), excluding soft-deleted products.
    /// Powers both the order screen's "Favorites" group and the dashboard's best-sellers chart (§6.5).
    /// </summary>
    Task<List<int>> GetTopProductIdsAsync(int count);

    Task<List<CategoryOptionDto>> GetCategoryOptionsAsync();

    Task<DashboardDto> GetDashboardAsync(StatisticsFilterRequest filter);
}
