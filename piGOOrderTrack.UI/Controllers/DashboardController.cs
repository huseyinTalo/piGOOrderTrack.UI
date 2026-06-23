using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class DashboardController : Controller
{
    private readonly IStatisticsService _statisticsService;

    public DashboardController(IStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Categories = await _statisticsService.GetCategoryOptionsAsync();
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Data(DateTime? from, DateTime? to, string? hours, string? categoryIds)
    {
        var filter = new StatisticsFilterRequest
        {
            From = from,
            To = to,
            Hours = ParseIntList(hours),
            CategoryIds = ParseIntList(categoryIds)
        };

        var dashboard = await _statisticsService.GetDashboardAsync(filter);
        return Json(dashboard);
    }

    private static List<int>? ParseIntList(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return null;
        }

        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToList();
    }
}
