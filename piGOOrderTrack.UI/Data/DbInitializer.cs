using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Data;

public static class DbInitializer
{
    public static async Task SeedAdminUserAsync(IServiceProvider services, IConfiguration configuration)
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        var email = configuration["Admin:Email"];
        var password = configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Admin:Email and Admin:Password must be configured to seed the admin account.");
        }

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return;
        }

        var adminUser = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(adminUser, password);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed admin user: {errors}");
        }
    }

    /// <summary>
    /// Seeds the system "İndirim" (Discount) payment method. It is marked IsSystem,
    /// cannot be deleted, and a soft-deleted copy is restored on startup.
    /// </summary>
    public static async Task SeedSystemPaymentMethodsAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var clock = services.GetRequiredService<IClock>();

        var discount = await db.PaymentMethods
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(pm => pm.Name == "İndirim");

        var now = clock.Now;
        if (discount is null)
        {
            db.PaymentMethods.Add(new PaymentMethod
            {
                Name = "İndirim",
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }
        else if (!discount.IsSystem || discount.IsDeleted)
        {
            discount.IsSystem = true;
            discount.IsDeleted = false;
            discount.UpdatedAt = now;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// One-time auto-layout: spreads tables sitting at (0,0) within their own region grid.
    /// Groups by RegionId so each region's tables are arranged independently.
    /// </summary>
    public static async Task AutoLayoutTablesAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();

        var regions = await db.Regions
            .IgnoreQueryFilters()
            .Where(r => !r.IsDeleted)
            .Select(r => new { r.Id, r.GridWidth, r.GridHeight })
            .ToListAsync();

        var tables = await db.Tables
            .IgnoreQueryFilters()
            .Where(t => !t.IsDeleted)
            .OrderBy(t => t.Name)
            .ToListAsync();

        bool anyChanged = false;
        const double spacing = 100;
        const double originTolerance = 0.001;

        foreach (var region in regions)
        {
            var regionTables = tables.Where(t => t.RegionId == region.Id).ToList();
            int cols = Math.Max(1, (int)(region.GridWidth / spacing));
            int idx = 0;

            foreach (var t in regionTables)
            {
                if (Math.Abs(t.PosX) < originTolerance && Math.Abs(t.PosY) < originTolerance)
                {
                    t.PosX = (idx % cols) * spacing + 10;
                    t.PosY = (idx / cols) * spacing + 10;
                    anyChanged = true;
                }
                idx++;
            }
        }

        if (anyChanged)
            await db.SaveChangesAsync();
    }
}
