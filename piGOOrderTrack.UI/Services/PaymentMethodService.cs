using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class PaymentMethodService : IPaymentMethodService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public PaymentMethodService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<List<PaymentMethodViewModel>> GetAllAsync()
    {
        return await _db.PaymentMethods
            .AsNoTracking()
            .OrderBy(pm => pm.Name)
            .Select(pm => new PaymentMethodViewModel { Id = pm.Id, Name = pm.Name })
            .ToListAsync();
    }

    public async Task<PaymentMethodFormViewModel?> GetForEditAsync(int id)
    {
        return await _db.PaymentMethods
            .AsNoTracking()
            .Where(pm => pm.Id == id)
            .Select(pm => new PaymentMethodFormViewModel { Id = pm.Id, Name = pm.Name })
            .FirstOrDefaultAsync();
    }

    public async Task<List<PaymentMethodOptionViewModel>> GetActiveOptionsAsync()
    {
        return await _db.PaymentMethods
            .AsNoTracking()
            .OrderBy(pm => pm.Name)
            .Select(pm => new PaymentMethodOptionViewModel { Id = pm.Id, Name = pm.Name, IsSystem = pm.IsSystem })
            .ToListAsync();
    }

    public async Task CreateAsync(PaymentMethodFormViewModel model)
    {
        var now = _clock.Now;
        var paymentMethod = new PaymentMethod
        {
            Name = model.Name.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.PaymentMethods.Add(paymentMethod);
        await _db.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(PaymentMethodFormViewModel model)
    {
        var paymentMethod = await _db.PaymentMethods.FirstOrDefaultAsync(pm => pm.Id == model.Id);
        if (paymentMethod is null)
        {
            return false;
        }

        paymentMethod.Name = model.Name.Trim();
        paymentMethod.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteAsync(int id)
    {
        var paymentMethod = await _db.PaymentMethods.FirstOrDefaultAsync(pm => pm.Id == id);
        if (paymentMethod is null)
        {
            return false;
        }

        if (paymentMethod.IsSystem)
        {
            return false;   // system methods ("İndirim") cannot be deleted
        }

        paymentMethod.IsDeleted = true;
        paymentMethod.UpdatedAt = _clock.Now;
        await _db.SaveChangesAsync();
        return true;
    }
}
