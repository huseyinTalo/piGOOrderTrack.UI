using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class TableFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Masa adı zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Masa Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bölge seçimi zorunludur.")]
    [Display(Name = "Bölge")]
    public int RegionId { get; set; }

    public List<RegionOptionViewModel> RegionOptions { get; set; } = new();
}
