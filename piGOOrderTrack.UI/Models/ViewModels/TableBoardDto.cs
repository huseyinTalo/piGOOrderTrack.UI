namespace piGOOrderTrack.UI.Models.ViewModels;

public class TableBoardRegionDto
{
    public string RegionName { get; set; } = string.Empty;
    public List<TableBoardItemDto> Tables { get; set; } = new();
}

public class TableBoardItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsOccupied { get; set; }
    public int? OpenOrderId { get; set; }
}
