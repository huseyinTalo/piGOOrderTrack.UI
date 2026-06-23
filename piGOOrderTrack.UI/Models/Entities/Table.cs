namespace piGOOrderTrack.UI.Models.Entities;

public class Table
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RegionId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Region Region { get; set; } = null!;
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
