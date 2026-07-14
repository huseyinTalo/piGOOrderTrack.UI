namespace piGOOrderTrack.UI.Models.Entities;

public class Table
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RegionId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Floor-plan geometry (logical coordinate space: 1200×800)
    public double PosX { get; set; } = 0;
    public double PosY { get; set; } = 0;
    public double Width { get; set; } = 160;
    public double Height { get; set; } = 110;
    public double Rotation { get; set; } = 0;
    public TableShape Shape { get; set; } = TableShape.Rectangle;
    public int? Seats { get; set; }

    public Region Region { get; set; } = null!;
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
