using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class DashboardController : Controller
{
    private readonly IStatisticsService _statisticsService;

    public DashboardController(IStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    public IActionResult Index() => View();

    /// <summary>Card summary. from/to are LOCAL date-times ("yyyy-MM-ddTHH:mm"); default = current business day (06:00 → 03:00).</summary>
    [HttpGet]
    public async Task<IActionResult> Summary(DateTime? from, DateTime? to)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        var summary = await _statisticsService.GetSummaryAsync(fromUtc, toUtc);
        return Json(summary);
    }

    /// <summary>Product sales report. Same window semantics as Summary; optional category filter.</summary>
    [HttpGet]
    public async Task<IActionResult> ProductSales(DateTime? from, DateTime? to, int? categoryId)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        var rows = await _statisticsService.GetProductSalesAsync(fromUtc, toUtc, categoryId);
        return Json(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        return Json(await _statisticsService.GetCategoryOptionsAsync());
    }

    private static (DateTime FromUtc, DateTime ToUtc) ResolveWindow(DateTime? from, DateTime? to)
    {
        if (from is null && to is null)
        {
            return BusinessDay.CurrentWindow();
        }

        var current = BusinessDay.CurrentWindow();
        var fromUtc = from is null ? current.FromUtc : BusinessDay.ToUtc(from.Value);
        var toUtc = to is null ? current.ToUtc : BusinessDay.ToUtc(to.Value);
        return (fromUtc, toUtc);
    }
}
