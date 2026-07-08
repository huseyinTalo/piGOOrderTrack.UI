namespace piGOOrderTrack.UI.Models.Entities;

public class Region
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Floor-plan: each region has its own grid canvas
    public double GridWidth { get; set; } = 600;
    public double GridHeight { get; set; } = 400;

    public ICollection<Table> Tables { get; set; } = new List<Table>();
}
