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

    public async Task<IActionResult> Create(string? returnUrl)
    {
        var model = new ProductFormViewModel
        {
            CategoryOptions = await _productService.GetCategoryOptionsAsync()
        };
        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model, string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            model.CategoryOptions = await _productService.GetCategoryOptionsAsync();
            ViewData["ReturnUrl"] = returnUrl;
            return View(model);
        }

        await _productService.CreateAsync(model);
        return RedirectToList(returnUrl);
    }

    public async Task<IActionResult> Edit(int id, string? returnUrl)
    {
        var model = await _productService.GetForEditAsync(id);
        if (model is null)
        {
            return NotFound();
        }
        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormViewModel model, string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            model.CategoryOptions = await _productService.GetCategoryOptionsAsync();
            ViewData["ReturnUrl"] = returnUrl;
            return View(model);
        }

        var updated = await _productService.UpdateAsync(model);
        if (!updated)
        {
            return NotFound();
        }
        return RedirectToList(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnUrl)
    {
        await _productService.SoftDeleteAsync(id);
        return RedirectToList(returnUrl);
    }

    public sealed record ReorderRequest(int CategoryId, List<int> OrderedIds);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder([FromBody] ReorderRequest request)
    {
        if (request is null || request.CategoryId <= 0 || request.OrderedIds is not { Count: > 0 })
        {
            return BadRequest(new { error = "Sıralanacak kayıt yok." });
        }

        var ok = await _productService.ReorderAsync(request.CategoryId, request.OrderedIds);
        if (!ok)
        {
            return BadRequest(new { error = "Sıralama geçersiz. Sayfayı yenileyip tekrar deneyin." });
        }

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

    /// <summary>Redirects back to the list view the user came from (sort/filter preserved),
    /// falling back to a bare Index. Open-redirect safe via Url.IsLocalUrl.</summary>
    private IActionResult RedirectToList(string? returnUrl)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }
}
