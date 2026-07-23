namespace piGOOrderTrack.UI.Models.ViewModels;

public class ProductListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public bool TrackStock { get; set; }
    public int StockQuantity { get; set; }
    public bool IsStarred { get; set; }
    public int DisplayOrder { get; set; }
    public string? Color { get; set; }
    public int CategoryId { get; set; }
    public int CategoryDisplayOrder { get; set; }
}
