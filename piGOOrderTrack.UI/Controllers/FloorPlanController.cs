using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class FloorPlanController : Controller
{
    private readonly IFloorPlanService _floorPlanService;

    public FloorPlanController(IFloorPlanService floorPlanService)
    {
        _floorPlanService = floorPlanService;
    }

    // Edit mode (admin)
    public IActionResult Index() => View();

    // Live mode (operational — default landing page after login)
    public IActionResult Live() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new piGOOrderTrack.UI.Models.ErrorViewModel
        {
            RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }

    [HttpGet]
    public async Task<IActionResult> Data()
    {
        var plan = await _floorPlanService.GetPlanAsync();
        return Json(plan);
    }

    // ─── Table operations ─────────────────────────────────────────────────────

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLayout([FromBody] List<SaveLayoutItemDto> items)
    {
        if (items is null || items.Count == 0)
            return BadRequest(new { error = "Kaydedilecek masa yok." });

        await _floorPlanService.SaveLayoutAsync(items);
        return Ok(new { success = true });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTable([FromBody] CreateTableOnPlanDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { error = "Masa adı zorunludur." });
        if (dto.RegionId <= 0)
            return BadRequest(new { error = "Bölge seçilmelidir." });

        var table = await _floorPlanService.CreateTableOnPlanAsync(dto);
        return Json(table);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTable([FromBody] DeleteTableRequest request)
    {
        var deleted = await _floorPlanService.DeleteTableAsync(request.TableId);
        if (!deleted)
            return BadRequest(new { error = "Masa bulunamadı." });

        return Ok(new { success = true });
    }

    // ─── Region operations ────────────────────────────────────────────────────

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRegion([FromBody] CreateRegionDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { error = "Bölge adı zorunludur." });

        var region = await _floorPlanService.CreateRegionAsync(dto);
        return Json(region);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameRegion([FromBody] RenameRegionDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { error = "Bölge adı zorunludur." });

        var ok = await _floorPlanService.RenameRegionAsync(dto.RegionId, dto.Name);
        if (!ok)
            return BadRequest(new { error = "Bölge bulunamadı." });

        return Ok(new { success = true });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResizeRegion([FromBody] ResizeRegionDto dto)
    {
        var ok = await _floorPlanService.ResizeRegionAsync(dto.RegionId, dto.GridWidth, dto.GridHeight);
        if (!ok)
            return BadRequest(new { error = "Bölge bulunamadı." });

        return Ok(new { success = true });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRegion([FromBody] DeleteRegionRequest request)
    {
        var ok = await _floorPlanService.DeleteRegionAsync(request.RegionId);
        if (!ok)
            return BadRequest(new { error = "Bölge silinemiyor. Önce bölgedeki tüm masaları silin." });

        return Ok(new { success = true });
    }
}

public class DeleteTableRequest  { public int TableId  { get; set; } }
