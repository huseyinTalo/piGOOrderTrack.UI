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
    public async Task ProductPicker_returns_one_group_per_category_regardless_of_product_count()
    {
        // Regression: AsNoTracking materializes a distinct Category instance per product,
        // so grouping by the entity (reference equality) produced one group per PRODUCT.
        var now = _clock.Now;
        var drinks = new Category { Name = "İçecekler", DisplayOrder = 1, CreatedAt = now, UpdatedAt = now };
        var desserts = new Category { Name = "Tatlılar", DisplayOrder = 2, CreatedAt = now, UpdatedAt = now };
        for (var i = 1; i <= 5; i++)
            _db.Add(new Product { Name = $"İçecek {i}", Price = 10m, Category = drinks, DisplayOrder = i, CreatedAt = now, UpdatedAt = now });
        for (var i = 1; i <= 2; i++)
            _db.Add(new Product { Name = $"Tatlı {i}", Price = 20m, Category = desserts, DisplayOrder = i, IsStarred = i == 1, CreatedAt = now, UpdatedAt = now });
        await _db.SaveChangesAsync();

        var groups = await _service.GetProductPickerAsync();

        // ★ Favoriler (single group) + exactly ONE group per category, in DisplayOrder.
        Assert.Equal(new[] { "★ Favoriler", "İçecekler", "Tatlılar" }, groups.Select(g => g.GroupName).ToArray());
        Assert.Equal(5, groups.Single(g => g.GroupName == "İçecekler").Products.Count);
        Assert.Equal(2, groups.Single(g => g.GroupName == "Tatlılar").Products.Count);
        Assert.Single(groups.Single(g => g.GroupName == "★ Favoriler").Products);
    }

    [Fact]
    public async Task PaidQuantity_and_allocations_are_written_only_by_AddPayment_and_refunded_on_delete()
    {
        // Scenario: 12 teas, operator "selects" 3 units in the modal. Selection is
        // purely client-side — until AddPayment runs, the DB must stay at 0/12.
        var (table, product, method) = await SeedAsync();
        var draft = await _service.SaveDraftAsync(table.Id, null, new List<DraftItemDto>
        {
            new() { ProductId = product.Id, Quantity = 12 }   // 12 × 30 = 360
        });
        Assert.True(draft.Success, draft.Error);
        var itemId = draft.Order!.Items.Single().Id;

        // Nothing has paid units or allocations after save/selection.
        Assert.Equal(0, (await _db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == itemId)).PaidQuantity);
        Assert.Empty(_db.PaymentAllocations.AsNoTracking());

        // "Ödeme Al" with 3 selected units (amount MUST equal the selection sum).
        var pay = await _service.AddPaymentAsync(draft.Order.Id, method.Id, 90m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 3 } });
        Assert.True(pay.Success, pay.Error);

        var itemAfterPay = await _db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == itemId);
        Assert.Equal(3, itemAfterPay.PaidQuantity);          // remaining = 9 (0/9 counter)
        var alloc = await _db.PaymentAllocations.AsNoTracking().SingleAsync();
        Assert.Equal(3, alloc.Quantity);
        Assert.Equal(itemId, alloc.OrderItemId);

        // Amount ≠ selection sum → rejected AND no partial PaidQuantity leak.
        var mismatch = await _service.AddPaymentAsync(draft.Order.Id, method.Id, 50m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 2 } });
        Assert.False(mismatch.Success);
        Assert.Equal(3, (await _db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == itemId)).PaidQuantity);
        Assert.Equal(1, await _db.PaymentAllocations.AsNoTracking().CountAsync());

        // Deleting the payment refunds the units and removes the allocations.
        var paymentId = pay.Order!.Payments.Single().Id;
        var remove = await _service.RemovePaymentAsync(paymentId, null);
        Assert.True(remove.Success, remove.Error);
        Assert.Equal(0, (await _db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == itemId)).PaidQuantity);
        Assert.Empty(_db.PaymentAllocations.AsNoTracking());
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

public class PaymentAllocationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly FakeClock _clock = new();
    private readonly OrderService _service;

    public PaymentAllocationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        _db = new ApplicationDbContext(options);
        _db.Database.EnsureCreated();
        _service = new OrderService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _connection.Dispose(); }

    private async Task<(Table Table, Table Table2, Product Tea, PaymentMethod Cash)> SeedAsync()
    {
        var now = _clock.Now;
        var region = new Region { Name = "Salon", CreatedAt = now, UpdatedAt = now };
        var table = new Table { Name = "M1", Region = region, CreatedAt = now, UpdatedAt = now };
        var table2 = new Table { Name = "M2", Region = region, CreatedAt = now, UpdatedAt = now };
        var category = new Category { Name = "İçecek", CreatedAt = now, UpdatedAt = now };
        var tea = new Product { Name = "Çay", Price = 10m, Category = category, CreatedAt = now, UpdatedAt = now };
        var cash = new PaymentMethod { Name = "Nakit", CreatedAt = now, UpdatedAt = now };
        _db.AddRange(region, table, table2, category, tea, cash);
        await _db.SaveChangesAsync();
        return (table, table2, tea, cash);
    }

    private async Task<(int OrderId, int ItemId)> OpenTeaOrderAsync(int tableId, int productId, int qty)
    {
        var draft = await _service.SaveDraftAsync(tableId, null, new List<DraftItemDto>
        {
            new() { ProductId = productId, Quantity = qty }
        });
        Assert.True(draft.Success, draft.Error);
        return (draft.Order!.Id, draft.Order.Items.Single().Id);
    }

    [Fact]
    public async Task Scenario_12_tea_pay_3_then_9_then_delete_refunds()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 12);   // 0/12, total 120

        // 3 seç → Ödeme Al → 0/9
        var pay1 = await _service.AddPaymentAsync(orderId, cash.Id, 30m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 3 } });
        Assert.True(pay1.Success, pay1.Error);
        Assert.Equal(3, pay1.Order!.Items.Single().PaidQuantity);
        Assert.Equal(1, await _db.PaymentAllocations.CountAsync());

        // 9 seç → Ödeme Al → 0/0 (kalem tamamen ödendi)
        var pay2 = await _service.AddPaymentAsync(orderId, cash.Id, 90m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 9 } });
        Assert.True(pay2.Success, pay2.Error);
        Assert.Equal(12, pay2.Order!.Items.Single().PaidQuantity);

        // Son ödemeyi sil → iade → 0/9
        var payment2Id = pay2.Order.Payments.OrderBy(p => p.Id).Last().Id;
        var removed = await _service.RemovePaymentAsync(payment2Id, null);
        Assert.True(removed.Success, removed.Error);
        Assert.Equal(3, removed.Order!.Items.Single().PaidQuantity);
        Assert.Equal(1, await _db.PaymentAllocations.CountAsync());   // pay2's allocation is gone
    }

    [Fact]
    public async Task Selection_cannot_exceed_remaining_units()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 5);

        var ok = await _service.AddPaymentAsync(orderId, cash.Id, 30m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 3 } });
        Assert.True(ok.Success, ok.Error);

        var over = await _service.AddPaymentAsync(orderId, cash.Id, 30m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 3 } });
        Assert.False(over.Success);   // remaining is 2
    }

    [Fact]
    public async Task Allocation_amount_must_match_selection_sum()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 5);

        var mismatch = await _service.AddPaymentAsync(orderId, cash.Id, 25m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 3 } });   // sum is 30
        Assert.False(mismatch.Success);
    }

    [Fact]
    public async Task Manual_amount_payment_touches_no_counters()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, _) = await OpenTeaOrderAsync(table.Id, tea.Id, 5);

        var pay = await _service.AddPaymentAsync(orderId, cash.Id, 20m);   // mode (b)
        Assert.True(pay.Success, pay.Error);
        Assert.Equal(0, pay.Order!.Items.Single().PaidQuantity);
        Assert.Equal(0, await _db.PaymentAllocations.CountAsync());
    }

    [Fact]
    public async Task Item_with_paid_units_cannot_be_cancelled()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 5);

        await _service.AddPaymentAsync(orderId, cash.Id, 10m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 1 } });

        var cancel = await _service.CancelItemAsync(itemId, "müşteri vazgeçti");
        Assert.False(cancel.Success);

        // Ödeme silinince iade edilir ve iptal mümkün olur
        var order = await _service.GetOrderAsync(orderId);
        var removed = await _service.RemovePaymentAsync(order!.Payments.Single().Id, null);
        Assert.True(removed.Success, removed.Error);

        var cancel2 = await _service.CancelItemAsync(itemId, "müşteri vazgeçti");
        Assert.True(cancel2.Success, cancel2.Error);
    }

    [Fact]
    public async Task No_overpayment_rule_still_holds_with_allocations()
    {
        var (table, _, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 2);   // total 20

        await _service.AddPaymentAsync(orderId, cash.Id, 15m);                  // manual partial
        var over = await _service.AddPaymentAsync(orderId, cash.Id, 20m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 2 } });
        Assert.False(over.Success);   // 15 + 20 > 20 → §5.4
    }

    [Fact]
    public async Task Merge_carries_paid_quantity_and_allocations()
    {
        var (table, table2, tea, cash) = await SeedAsync();
        var (orderId, itemId) = await OpenTeaOrderAsync(table.Id, tea.Id, 4);   // source
        var (targetOrderId, _) = await OpenTeaOrderAsync(table2.Id, tea.Id, 1); // target occupied

        await _service.AddPaymentAsync(orderId, cash.Id, 20m,
            new List<PaymentAllocationDto> { new() { OrderItemId = itemId, Quantity = 2 } });

        var merged = await _service.TransferOrderAsync(orderId, table2.Id);
        Assert.True(merged.Success, merged.Error);
        Assert.Equal(targetOrderId, merged.Order!.Id);

        var movedItem = merged.Order.Items.Single(i => i.Id == itemId);
        Assert.Equal(2, movedItem.PaidQuantity);
        var alloc = await _db.PaymentAllocations.SingleAsync();
        Assert.Equal(itemId, alloc.OrderItemId);
    }
}
