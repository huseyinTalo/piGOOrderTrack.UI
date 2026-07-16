using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Kategori adı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Kategori Adı")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Renk")]
    [RegularExpression("^#([0-9a-fA-F]{6})$", ErrorMessage = "Renk #RRGGBB biçiminde olmalıdır.")]
    public string? Color { get; set; }
}
