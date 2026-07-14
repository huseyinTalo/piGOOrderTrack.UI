using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Models.Entities;

namespace piGOOrderTrack.UI.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Region> Regions => Set<Region>();
    public DbSet<Table> Tables => Set<Table>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Category>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        builder.Entity<Product>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.Price).HasColumnType("decimal(18,2)");
            entity.Property(e => e.IsStarred).HasDefaultValue(false);
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasIndex(e => e.CategoryId);
            entity.HasOne(e => e.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockMovement>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasOne(e => e.Product)
                .WithMany(p => p.StockMovements)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.RelatedOrderItem)
                .WithMany()
                .HasForeignKey(e => e.RelatedOrderItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Region>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.Property(e => e.GridWidth).HasDefaultValue(600.0);
            entity.Property(e => e.GridHeight).HasDefaultValue(400.0);
        });

        builder.Entity<Table>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasOne(e => e.Region)
                .WithMany(r => r.Tables)
                .HasForeignKey(e => e.RegionId)
                .OnDelete(DeleteBehavior.Restrict);

            // Floor-plan geometry columns with defaults matching the entity defaults
            entity.Property(e => e.PosX).HasDefaultValue(0.0);
            entity.Property(e => e.PosY).HasDefaultValue(0.0);
            entity.Property(e => e.Width).HasDefaultValue(160.0);
            entity.Property(e => e.Height).HasDefaultValue(110.0);
            entity.Property(e => e.Rotation).HasDefaultValue(0.0);
            entity.Property(e => e.Shape).HasDefaultValue(TableShape.Rectangle);
        });

        builder.Entity<PaymentMethod>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        builder.Entity<Order>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.TableId);
            entity.HasOne(e => e.Table)
                .WithMany(t => t.Orders)
                .HasForeignKey(e => e.TableId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.MergedIntoOrder)
                .WithMany()
                .HasForeignKey(e => e.MergedIntoOrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderItem>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.UnitPriceAtSale).HasColumnType("decimal(18,2)");
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasOne(e => e.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Product)
                .WithMany(p => p.OrderItems)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Payment>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");
            // Soft delete: deleted payments never count toward PaidAmount / statistics;
            // the deleted-payments report reads them via IgnoreQueryFilters().
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.PaymentMethodId);
            entity.HasIndex(e => e.PaidAt);
            entity.HasOne(e => e.Order)
                .WithMany(o => o.Payments)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.PaymentMethod)
                .WithMany(pm => pm.Payments)
                .HasForeignKey(e => e.PaymentMethodId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PaymentAllocation>(entity =>
        {
            // Id policy: PK is ALWAYS database-generated (SQL Server IDENTITY); never set manually.
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.HasIndex(e => e.PaymentId);
            entity.HasIndex(e => e.OrderItemId);
            entity.HasOne(e => e.Payment)
                .WithMany(pm => pm.Allocations)
                .HasForeignKey(e => e.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.OrderItem)
                .WithMany(i => i.Allocations)
                .HasForeignKey(e => e.OrderItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
