using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Tests;

/// <summary>Deterministic clock for tests — proves IClock is the single time source.</summary>
public class FakeClock : IClock
{
    public DateTime Now { get; set; } = new(2026, 7, 12, 20, 20, 0);
    public DateTime Today => Now.Date;
}

public class OrderServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly FakeClock _clock = new();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new ApplicationDbContext(options);
        _db.Database.EnsureCreated();
        _service = new OrderService(_db, _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private async Task<(Table Table, Product Product, PaymentMethod Method)> SeedAsync()
    {
        var now = _clock.Now;
        var region = new Region { Name = "Salon", CreatedAt = now, UpdatedAt = now };
        var table = new Table { Name = "M1", Region = region, CreatedAt = now, UpdatedAt = now };
        var category = new Category { Name = "İçecek", CreatedAt = now, UpdatedAt = now };
        var product = new Product { Name = "Çay", Price = 30m, Category = category, CreatedAt = now, UpdatedAt = now };
        var method = new PaymentMethod { Name = "Nakit", CreatedAt = now, UpdatedAt = now };

        _db.AddRange(region, table, category, product, method);
        await _db.SaveChangesAsync();
        return (table, product, method);
    }

    [Fact]
    public async Task SaveDraft_creates_order_and_items_with_database_generated_ids()
    {
        var (table, product, _) = await SeedAsync();

        var result = await _service.SaveDraftAsync(table.Id, "Ali", new List<DraftItemDto>
        {
            new() { ProductId = product.Id, Quantity = 3 }
        });

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Order);

        // Id policy: IDENTITY generates the key; EF fills entity.Id after SaveChanges.
        Assert.True(result.Order!.Id > 0);
        Assert.All(result.Order.Items, i => Assert.True(i.Id > 0));

        var dbOrder = await _db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == result.Order.Id);
        Assert.Single(dbOrder.Items);
        Assert.DoesNotContain(dbOrder.Items, i => i.Id == 0);
    }

    [Fact]
    public async Task Timestamps_come_from_IClock_local_time_not_utc()
    {
        var (table, product, _) = await SeedAsync();
        _clock.Now = new DateTime(2026, 7, 12, 20, 20, 0);   // wall clock 20:20

        var result = await _service.SaveDraftAsync(table.Id, null, new List<DraftItemDto>
        {
            new() { ProductId = product.Id, Quantity = 1 }
        });

        Assert.True(result.Success, result.Error);

        var order = await _db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == result.Order!.Id);
        // 20:20 stays 20:20 — no silent UTC shift (the 3-hour bug).
        Assert.Equal(new DateTime(2026, 7, 12, 20, 20, 0), order.OpenedAt);
        Assert.Equal(new DateTime(2026, 7, 12, 20, 20, 0), order.Items.Single().CreatedAt);
    }

    [Fact]
    public async Task AddPayment_and_close_use_generated_ids_and_clock()
    {
        var (table, product, method) = await SeedAsync();

        var draft = await _service.SaveDraftAsync(table.Id, null, new List<DraftItemDto>
        {
            new() { ProductId = product.Id, Quantity = 2 }   // total 60
        });
        Assert.True(draft.Success, draft.Error);

        _clock.Now = new DateTime(2026, 7, 12, 21, 5, 0);
        var pay = await _service.AddPaymentAsync(draft.Order!.Id, method.Id, 60m);
        Assert.True(pay.Success, pay.Error);
        Assert.All(pay.Order!.Payments, p => Assert.True(p.Id > 0));
        Assert.Equal(new DateTime(2026, 7, 12, 21, 5, 0), pay.Order.Payments.Single().PaidAt);

        var close = await _service.CloseOrderAsync(draft.Order.Id);
        Assert.True(close.Success, close.Error);
        Assert.Equal(new DateTime(2026, 7, 12, 21, 5, 0), close.Order!.ClosedAt);
    }

    [Fact]
    public async Task CancelItem_requires_reason_of_at_least_five_chars()
    {
        var (table, product, _) = await SeedAsync();
        var draft = await _service.SaveDraftAsync(table.Id, null, new List<DraftItemDto>
        {
            new() { ProductId = product.Id, Quantity = 1 }
        });
        var itemId = draft.Order!.Items.Single().Id;

        var tooShort = await _service.CancelItemAsync(itemId, "kısa");
        Assert.False(tooShort.Success);

        var ok = await _service.CancelItemAsync(itemId, "müşteri vazgeçti");
        Assert.True(ok.Success, ok.Error);
    }
}
