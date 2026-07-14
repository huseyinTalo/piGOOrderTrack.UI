namespace piGOOrderTrack.UI.Models.Entities;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }        // manual sort order (drag & drop); drives picker tab/card order
    public string? Color { get; set; }           // hex, e.g. "#3B82F6"; paints picker cards
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
