using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly IStockService _stockService;

    public ProductsController(IProductService productService, IStockService stockService)
    {
        _productService = productService;
        _stockService = stockService;
    }

    public async Task<IActionResult> Index()
    {
        var products = await _productService.GetAllAsync();
        return View(products);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _productService.GetDetailsAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    public async Task<IActionResult> Create()
    {
        var model = new ProductFormViewModel
        {
            CategoryOptions = await _productService.GetCategoryOptionsAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.CategoryOptions = await _productService.GetCategoryOptionsAsync();
            return View(model);
        }

        await _productService.CreateAsync(model);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _productService.GetForEditAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.CategoryOptions = await _productService.GetCategoryOptionsAsync();
            return View(model);
        }

        var updated = await _productService.UpdateAsync(model);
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
        await _productService.SoftDeleteAsync(id);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder([FromBody] List<int> orderedIds)
    {
        if (orderedIds is null || orderedIds.Count == 0)
        {
            return BadRequest(new { error = "Sıralanacak kayıt yok." });
        }

        await _productService.ReorderAsync(orderedIds);
        return Ok(new { success = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStar(int id)
    {
        var isStarred = await _productService.ToggleStarAsync(id);
        if (isStarred is null)
        {
            return BadRequest(new { error = "Ürün bulunamadı." });
        }

        return Json(new { isStarred });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(StockAdjustViewModel model)
    {
        if (ModelState.IsValid)
        {
            await _stockService.AdjustStockAsync(model.ProductId, model.Delta, model.Note);
        }

        return RedirectToAction(nameof(Details), new { id = model.ProductId });
    }
}
