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
    /// One-time auto-layout pass: spreads tables that all sit at (0,0) across a grid.
    /// Call after applying the AddFloorPlanGeometry migration.
    /// </summary>
    public static async Task AutoLayoutTablesAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();

        // Only touch tables where everything is at origin (default/unplaced)
        var tables = await db.Tables
            .IgnoreQueryFilters()
            .Where(t => !t.IsDeleted)
            .OrderBy(t => t.RegionId).ThenBy(t => t.Name)
            .ToListAsync();

        bool anyChanged = false;
        const int cols = 10;
        const double spacing = 100;
        const double originTolerance = 0.001;

        int idx = 0;
        foreach (var t in tables)
        {
            if (Math.Abs(t.PosX) < originTolerance && Math.Abs(t.PosY) < originTolerance)
            {
                t.PosX = (idx % cols) * spacing + 20;
                t.PosY = (idx / cols) * spacing + 20;
                anyChanged = true;
            }
            idx++;
        }

        if (anyChanged)
        {
            await db.SaveChangesAsync();
        }
    }
}
