using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public interface IPaymentMethodService
{
    Task<List<PaymentMethodViewModel>> GetAllAsync();
    Task<PaymentMethodFormViewModel?> GetForEditAsync(int id);
    Task<List<PaymentMethodOptionViewModel>> GetActiveOptionsAsync();
    Task CreateAsync(PaymentMethodFormViewModel model);
    Task<bool> UpdateAsync(PaymentMethodFormViewModel model);
    Task<bool> SoftDeleteAsync(int id);
}
