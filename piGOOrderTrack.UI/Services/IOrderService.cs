using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IOrderService
{
    Task<OrderDetailsDto?> GetOrderAsync(int orderId);
    Task<OrderDetailsDto?> GetActiveOrderForTableAsync(int tableId);
    Task<OrderServiceResult> OpenOrderAsync(int tableId, string? name);
    Task<OrderServiceResult> SetOrderNameAsync(int orderId, string? name);
    Task<OrderServiceResult> AddItemAsync(int orderId, int productId, int quantity);
    Task<OrderServiceResult> CancelItemAsync(int orderItemId);
    Task<OrderServiceResult> AddPaymentAsync(int orderId, int paymentMethodId, decimal amount);
    Task<OrderServiceResult> RemovePaymentAsync(int paymentId);
    Task<OrderServiceResult> TransferOrderAsync(int orderId, int targetTableId);
    Task<OrderServiceResult> CloseOrderAsync(int orderId);
    Task<List<ProductPickerGroupDto>> GetProductPickerAsync();
    Task<List<TableBoardRegionDto>> GetTableBoardAsync();
}
