using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class RegionFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Bölge adı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Bölge Adı")]
    public string Name { get; set; } = string.Empty;
}
