using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class ProductFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ürün adı zorunludur.")]
    [StringLength(150)]
    [Display(Name = "Ürün Adı")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Fiyat 0'dan büyük olmalıdır.")]
    [Display(Name = "Fiyat")]
    public decimal Price { get; set; }

    [Required(ErrorMessage = "Kategori seçimi zorunludur.")]
    [Display(Name = "Kategori")]
    public int CategoryId { get; set; }

    [Display(Name = "Stok Takibi")]
    public bool TrackStock { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Başlangıç stoğu negatif olamaz.")]
    [Display(Name = "Başlangıç Stoğu")]
    public int? InitialStockQuantity { get; set; }

    [Display(Name = "Renk")]
    [RegularExpression("^#([0-9a-fA-F]{6})$", ErrorMessage = "Renk #RRGGBB biçiminde olmalıdır.")]
    public string? Color { get; set; }

    public List<CategoryOptionViewModel> CategoryOptions { get; set; } = new();
}
