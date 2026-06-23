using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class PaymentMethodsController : Controller
{
    private readonly IPaymentMethodService _paymentMethodService;

    public PaymentMethodsController(IPaymentMethodService paymentMethodService)
    {
        _paymentMethodService = paymentMethodService;
    }

    public async Task<IActionResult> Index()
    {
        var paymentMethods = await _paymentMethodService.GetAllAsync();
        return View(paymentMethods);
    }

    public IActionResult Create()
    {
        return View(new PaymentMethodFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PaymentMethodFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await _paymentMethodService.CreateAsync(model);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _paymentMethodService.GetForEditAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PaymentMethodFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var updated = await _paymentMethodService.UpdateAsync(model);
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
        await _paymentMethodService.SoftDeleteAsync(id);
        return RedirectToAction(nameof(Index));
    }
}
