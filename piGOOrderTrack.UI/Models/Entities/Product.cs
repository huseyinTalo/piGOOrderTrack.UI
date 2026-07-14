namespace piGOOrderTrack.UI.Models.Entities;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public bool TrackStock { get; set; }
    public bool IsStarred { get; set; }
    public int DisplayOrder { get; set; }        // manual sort order (drag & drop); drives picker card order
    public string? Color { get; set; }           // hex; paints the product card
    public int StockQuantity { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Category Category { get; set; } = null!;
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
