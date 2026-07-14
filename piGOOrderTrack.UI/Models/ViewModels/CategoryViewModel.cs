namespace piGOOrderTrack.UI.Models.ViewModels;

public class CategoryViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int DisplayOrder { get; set; }
    public string? Color { get; set; }
}
