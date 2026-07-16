namespace piGOOrderTrack.UI.Models.ViewModels;

public class PaymentMethodOptionViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsSystem { get; set; }   // "İndirim" system method (discount)
}
