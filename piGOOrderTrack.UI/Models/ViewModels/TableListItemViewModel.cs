namespace piGOOrderTrack.UI.Models.ViewModels;

public class TableListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string RegionName { get; set; } = string.Empty;
    public int? Seats { get; set; }
}
