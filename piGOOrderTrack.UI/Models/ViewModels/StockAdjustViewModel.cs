using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class StockAdjustViewModel
{
    [Required]
    public int ProductId { get; set; }

    [Required(ErrorMessage = "Miktar zorunludur.")]
    [Display(Name = "Değişim Miktarı (+/-)")]
    public int Delta { get; set; }

    [StringLength(250)]
    [Display(Name = "Not")]
    public string? Note { get; set; }
}
