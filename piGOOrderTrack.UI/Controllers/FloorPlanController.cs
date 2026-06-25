using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class FloorPlanController : Controller
{
    private readonly IFloorPlanService _floorPlanService;
    private readonly ITableService _tableService;

    public FloorPlanController(IFloorPlanService floorPlanService, ITableService tableService)
    {
        _floorPlanService = floorPlanService;
        _tableService = tableService;
    }

    // Edit mode (admin)
    public async Task<IActionResult> Index()
    {
        ViewBag.Regions = await _tableService.GetRegionOptionsAsync();
        return View();
    }

    // Live mode (operational — replaces Orders/Board)
    public IActionResult Live()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Data()
    {
        var plan = await _floorPlanService.GetPlanAsync();
        return Json(plan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLayout([FromBody] List<SaveLayoutItemDto> items)
    {
        if (items is null || items.Count == 0)
        {
            return BadRequest(new { error = "Kaydedilecek masa yok." });
        }

        await _floorPlanService.SaveLayoutAsync(items);
        return Ok(new { success = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTable([FromBody] CreateTableOnPlanDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest(new { error = "Masa adı zorunludur." });
        }

        if (dto.RegionId <= 0)
        {
            return BadRequest(new { error = "Bölge seçilmelidir." });
        }

        var table = await _floorPlanService.CreateTableOnPlanAsync(dto);
        return Json(table);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTable([FromBody] DeleteTableRequest request)
    {
        var deleted = await _floorPlanService.DeleteTableAsync(request.TableId);
        if (!deleted)
        {
            return BadRequest(new { error = "Masa bulunamadı." });
        }

        return Ok(new { success = true });
    }
}

public class DeleteTableRequest
{
    public int TableId { get; set; }
}
