using piGOOrderTrack.UI.Models.Entities;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class StockMovementViewModel
{
    public DateTime CreatedAt { get; set; }
    public StockReason Reason { get; set; }
    public int ChangeQuantity { get; set; }
    public int ResultingStock { get; set; }
    public string? Note { get; set; }
}
