using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class OrdersController : Controller
{
    private readonly IOrderService _orderService;
    private readonly ITableService _tableService;
    private readonly IPaymentMethodService _paymentMethodService;

    public OrdersController(IOrderService orderService, ITableService tableService, IPaymentMethodService paymentMethodService)
    {
        _orderService = orderService;
        _tableService = tableService;
        _paymentMethodService = paymentMethodService;
    }

    public async Task<IActionResult> Board()
    {
        var board = await _orderService.GetTableBoardAsync();
        return View(board);
    }

    public async Task<IActionResult> Screen(int tableId)
    {
        var table = (await _tableService.GetAllAsync()).FirstOrDefault(t => t.Id == tableId);
        if (table is null)
        {
            return NotFound();
        }

        ViewBag.TableId = tableId;
        ViewBag.TableName = table.Name;
        ViewBag.TableSeats = table.Seats;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> GetActiveOrder(int tableId)
    {
        var order = await _orderService.GetActiveOrderForTableAsync(tableId);
        return Json(order);
    }

    [HttpGet]
    public async Task<IActionResult> GetOrder(int orderId)
    {
        var order = await _orderService.GetOrderAsync(orderId);
        if (order is null)
        {
            return NotFound();
        }

        return Json(order);
    }

    [HttpGet]
    public async Task<IActionResult> ProductPicker()
    {
        var groups = await _orderService.GetProductPickerAsync();
        return Json(groups);
    }

    [HttpGet]
    public async Task<IActionResult> PaymentMethods()
    {
        var methods = await _paymentMethodService.GetActiveOptionsAsync();
        return Json(methods);
    }

    [HttpGet]
    public async Task<IActionResult> AvailableTables(int excludeTableId)
    {
        var tables = await _tableService.GetAllAsync();
        return Json(tables.Where(t => t.Id != excludeTableId).Select(t => new { t.Id, t.Name, t.RegionName }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open([FromBody] OpenOrderRequest request)
    {
        var result = await _orderService.OpenOrderAsync(request.TableId, request.Name);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetName([FromBody] SetOrderNameRequest request)
    {
        var result = await _orderService.SetOrderNameAsync(request.OrderId, request.Name);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddItem([FromBody] AddItemRequest request)
    {
        var result = await _orderService.AddItemAsync(request.OrderId, request.ProductId, request.Quantity);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelItem([FromBody] CancelItemRequest request)
    {
        var result = await _orderService.CancelItemAsync(request.OrderItemId);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPayment([FromBody] AddPaymentRequest request)
    {
        var result = await _orderService.AddPaymentAsync(request.OrderId, request.PaymentMethodId, request.Amount);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePayment([FromBody] RemovePaymentRequest request)
    {
        var result = await _orderService.RemovePaymentAsync(request.PaymentId);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer([FromBody] TransferOrderRequest request)
    {
        var result = await _orderService.TransferOrderAsync(request.OrderId, request.TargetTableId);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDraft([FromBody] SaveDraftRequest request)
    {
        var result = await _orderService.SaveDraftAsync(request.TableId, request.Name, request.Items);
        return ResultToJson(result);
    }

    public IActionResult Closed() => View();

    [HttpGet]
    public async Task<IActionResult> ClosedList(DateTime? from, DateTime? to)
    {
        var fromValue = from is null ? DateTime.UtcNow.AddDays(-7) : BusinessDay.ToUtc(from.Value);
        var toValue = to is null ? DateTime.UtcNow : BusinessDay.ToUtc(to.Value);
        var orders = await _orderService.GetClosedOrdersAsync(fromValue, toValue);
        return Json(orders);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveClosedEdit([FromBody] ClosedOrderEditRequest request)
    {
        var result = await _orderService.SaveClosedOrderEditAsync(request);
        return ResultToJson(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close([FromBody] CloseOrderRequest request)
    {
        var result = await _orderService.CloseOrderAsync(request.OrderId);
        return ResultToJson(result);
    }

    private IActionResult ResultToJson(OrderServiceResult result)
    {
        if (!result.Success)
        {
            return BadRequest(new { error = result.Error });
        }

        return Json(result.Order);
    }
}
