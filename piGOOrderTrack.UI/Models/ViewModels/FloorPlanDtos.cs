using piGOOrderTrack.UI.Models.Entities;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class FloorPlanRegionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double GridWidth { get; set; }
    public double GridHeight { get; set; }
}

public class FloorPlanTableDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RegionId { get; set; }
    public string RegionName { get; set; } = string.Empty;
    public double PosX { get; set; }
    public double PosY { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double Rotation { get; set; }
    public TableShape Shape { get; set; }
    public int? Seats { get; set; }

    // Live-mode status fields
    public bool IsOccupied { get; set; }
    public int? OpenOrderId { get; set; }
    public DateTime? OpenedAt { get; set; }   // UTC; drives the client-side occupancy timer
    public string? OpenOrderName { get; set; }  // when set, shown INSTEAD of the table name on the live plan
}

public class FloorPlanDataDto
{
    public List<FloorPlanRegionDto> Regions { get; set; } = new();
    public List<FloorPlanTableDto> Tables { get; set; } = new();
}

public class SaveLayoutItemDto
{
    public int TableId { get; set; }
    public double PosX { get; set; }
    public double PosY { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double Rotation { get; set; }
    public int? RegionId { get; set; }
    public TableShape Shape { get; set; }
    public int? Seats { get; set; }
}

public class CreateTableOnPlanDto
{
    public string Name { get; set; } = string.Empty;
    public int RegionId { get; set; }
    public double PosX { get; set; }
    public double PosY { get; set; }
    public double Width { get; set; } = 160;
    public double Height { get; set; } = 110;
    public TableShape Shape { get; set; } = TableShape.Rectangle;
    public int? Seats { get; set; }
}

public class CreateRegionDto
{
    public string Name { get; set; } = string.Empty;
    public double GridWidth { get; set; } = 600;
    public double GridHeight { get; set; } = 400;
}

public class RenameRegionDto
{
    public int RegionId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ResizeRegionDto
{
    public int RegionId { get; set; }
    public double GridWidth { get; set; }
    public double GridHeight { get; set; }
}

public class DeleteRegionRequest
{
    public int RegionId { get; set; }
}
