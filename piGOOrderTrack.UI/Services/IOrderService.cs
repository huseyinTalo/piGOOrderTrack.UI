using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IOrderService
{
    Task<OrderDetailsDto?> GetOrderAsync(int orderId);
    Task<OrderDetailsDto?> GetActiveOrderForTableAsync(int tableId);
    Task<OrderServiceResult> OpenOrderAsync(int tableId, string? name);
    Task<OrderServiceResult> SetOrderNameAsync(int orderId, string? name);
    Task<OrderServiceResult> AddItemAsync(int orderId, int productId, int quantity);
    Task<OrderServiceResult> CancelItemAsync(int orderItemId, string? reason);
    Task<OrderServiceResult> AddPaymentAsync(int orderId, int paymentMethodId, decimal amount, List<PaymentAllocationDto>? allocations = null);
    Task<OrderServiceResult> RemovePaymentAsync(int paymentId, string? reason);
    Task<OrderServiceResult> TransferOrderAsync(int orderId, int targetTableId);
    Task<OrderServiceResult> CloseOrderAsync(int orderId);
    Task<List<ProductPickerGroupDto>> GetProductPickerAsync();

    /// <summary>Persists a client-side draft in one transaction: opens the order if the table has none, then adds all items (§5.12 stock rules apply).</summary>
    Task<OrderServiceResult> SaveDraftAsync(int tableId, string? name, List<DraftItemDto> items);

    Task<List<ClosedOrderListItemDto>> GetClosedOrdersAsync(DateTime from, DateTime to);

    /// <summary>Back-office correction of a Closed order (7-day window). Applies all edits atomically; order stays Closed and Paid == Total is re-validated.</summary>
    Task<OrderServiceResult> SaveClosedOrderEditAsync(ClosedOrderEditRequest request);
}
