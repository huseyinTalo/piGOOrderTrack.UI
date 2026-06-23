using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class TablesController : Controller
{
    private readonly ITableService _tableService;

    public TablesController(ITableService tableService)
    {
        _tableService = tableService;
    }

    public async Task<IActionResult> Index()
    {
        var tables = await _tableService.GetAllAsync();
        return View(tables);
    }

    public async Task<IActionResult> Create()
    {
        var model = new TableFormViewModel
        {
            RegionOptions = await _tableService.GetRegionOptionsAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TableFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.RegionOptions = await _tableService.GetRegionOptionsAsync();
            return View(model);
        }

        await _tableService.CreateAsync(model);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _tableService.GetForEditAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TableFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.RegionOptions = await _tableService.GetRegionOptionsAsync();
            return View(model);
        }

        var updated = await _tableService.UpdateAsync(model);
        if (!updated)
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await _tableService.SoftDeleteAsync(id);
        return RedirectToAction(nameof(Index));
    }
}
