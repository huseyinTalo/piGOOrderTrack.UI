namespace piGOOrderTrack.UI.Services;

public interface IStockService
{
    Task SetInitialStockAsync(int productId, int quantity);
    Task<bool> AdjustStockAsync(int productId, int delta, string? note);
}
