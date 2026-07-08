namespace piGOOrderTrack.UI.Models.ViewModels;

public class ProductDetailsViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public bool TrackStock { get; set; }
    public int StockQuantity { get; set; }
    public List<StockMovementViewModel> StockMovements { get; set; } = new();
}
