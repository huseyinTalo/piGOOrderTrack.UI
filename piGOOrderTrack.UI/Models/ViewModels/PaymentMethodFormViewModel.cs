using System.ComponentModel.DataAnnotations;

namespace piGOOrderTrack.UI.Models.ViewModels;

public class PaymentMethodFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ödeme yöntemi adı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Ödeme Yöntemi Adı")]
    public string Name { get; set; } = string.Empty;
}
