using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _db;

    private readonly IClock _clock;

    public OrderService(ApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<OrderDetailsDto?> GetOrderAsync(int orderId)
    {
        var order = await LoadOrderAsync(orderId);
        return order is null ? null : MapToDto(order);
    }

    public async Task<OrderDetailsDto?> GetActiveOrderForTableAsync(int tableId)
    {
        // IgnoreQueryFilters: soft-deleted products/methods must still hydrate on
        // HISTORICAL rows (a filtered ThenInclude would leave the navigation null
        // and crash MapToDto). Deleted PAYMENTS stay excluded via the filtered include.
        // AsNoTracking: without it, change-tracker fix-up re-attaches already-tracked
        // payments (e.g. one soft-deleted a moment ago in the same context) whose
        // PaymentMethod navigation was never loaded — the exact NRE in MapToDto.
        var order = await _db.Orders
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.TableId == tableId && o.Status == OrderStatus.Open);

        return order is null ? null : MapToDto(order);
    }

    public async Task<OrderServiceResult> OpenOrderAsync(int tableId, string? name)
    {
        var table = await _db.Tables.FirstOrDefaultAsync(t => t.Id == tableId);
        if (table is null)
        {
            return OrderServiceResult.Fail("Masa bulunamadı.");
        }

        var hasOpenOrder = await _db.Orders.AnyAsync(o => o.TableId == tableId && o.Status == OrderStatus.Open);
        if (hasOpenOrder)
        {
            return OrderServiceResult.Fail("Bu masada zaten açık bir sipariş var.");
        }

        var order = new Order
        {
            TableId = tableId,
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
            Status = OrderStatus.Open,
            OpenedAt = _clock.Now
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(order.Id))!);
    }

    public async Task<OrderServiceResult> SetOrderNameAsync(int orderId, string? name)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlerin adı değiştirilebilir.");
        }

        order.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<OrderServiceResult> AddItemAsync(int orderId, int productId, int quantity)
    {
        if (quantity < 1)
        {
            return OrderServiceResult.Fail("Adet en az 1 olmalıdır.");
        }

        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlere ürün eklenebilir.");
        }

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null)
        {
            return OrderServiceResult.Fail("Ürün bulunamadı.");
        }

        if (product.TrackStock && quantity > product.StockQuantity)
        {
            return OrderServiceResult.Fail($"Yetersiz stok. Kalan stok: {product.StockQuantity}.");
        }

        var now = _clock.Now;
        var item = new OrderItem
        {
            OrderId = orderId,
            ProductId = productId,
            Quantity = quantity,
            UnitPriceAtSale = product.Price,
            Status = OrderItemStatus.Active,
            CreatedAt = now
        };

        _db.OrderItems.Add(item);

        StockMovement? movement = null;
        if (product.TrackStock)
        {
            var newStock = product.StockQuantity - quantity;
            product.StockQuantity = newStock;
            movement = new StockMovement
            {
                ProductId = product.Id,
                ChangeQuantity = -quantity,
                Reason = StockReason.OrderSale,
                ResultingStock = newStock,
                CreatedAt = now
            };
            _db.StockMovements.Add(movement);
        }

        await _db.SaveChangesAsync();

        if (movement is not null)
        {
            movement.RelatedOrderItemId = item.Id;
            await _db.SaveChangesAsync();
        }

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<OrderServiceResult> CancelItemAsync(int orderItemId, string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
        {
            return OrderServiceResult.Fail("İptal açıklaması zorunludur (en az 5 karakter).");
        }

        var item = await _db.OrderItems
            .Include(i => i.Order).ThenInclude(o => o.Items)
            .Include(i => i.Order).ThenInclude(o => o.Payments)
            .Include(i => i.Product)
            .FirstOrDefaultAsync(i => i.Id == orderItemId);

        if (item is null)
        {
            return OrderServiceResult.Fail("Sipariş kalemi bulunamadı.");
        }

        if (item.Order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlerdeki kalemler iptal edilebilir.");
        }

        if (item.Status != OrderItemStatus.Active)
        {
            return OrderServiceResult.Fail("Bu kalem zaten iptal edilmiş.");
        }

        // Item-unit counterpart of §5.4: units already covered by a payment cannot
        // be cancelled — delete the covering payment first (which refunds the units).
        if (item.PaidQuantity > 0)
        {
            return OrderServiceResult.Fail($"Bu kalemin {item.PaidQuantity} adedi ödenmiş. İptal için önce ilgili ödemeyi silin.");
        }

        var lineTotal = item.Quantity * item.UnitPriceAtSale;
        var totalAmount = item.Order.Items.Where(i => i.Status == OrderItemStatus.Active).Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = item.Order.Payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);

        if (paidAmount > totalAmount - lineTotal)
        {
            return OrderServiceResult.Fail("Bu kalem iptal edilirse ödenen tutar toplam tutarı aşar. Önce ödeme(ler)i silin.");
        }

        var now = _clock.Now;
        item.Status = OrderItemStatus.Cancelled;
        item.CancelledAt = now;
        item.CancelReason = reason.Trim();

        if (item.Product.TrackStock)
        {
            var newStock = item.Product.StockQuantity + item.Quantity;
            item.Product.StockQuantity = newStock;
            _db.StockMovements.Add(new StockMovement
            {
                ProductId = item.ProductId,
                ChangeQuantity = item.Quantity,
                Reason = StockReason.OrderCancelRestore,
                ResultingStock = newStock,
                RelatedOrderItemId = item.Id,
                CreatedAt = now
            });
        }

        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(item.OrderId))!);
    }

    public async Task<OrderServiceResult> AddPaymentAsync(int orderId, int paymentMethodId, decimal amount, List<PaymentAllocationDto>? allocations = null)
    {
        if (amount <= 0)
        {
            return OrderServiceResult.Fail("Tutar 0'dan büyük olmalıdır.");
        }

        var order = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlere ödeme eklenebilir.");
        }

        var paymentMethod = await _db.PaymentMethods.FirstOrDefaultAsync(pm => pm.Id == paymentMethodId);
        if (paymentMethod is null)
        {
            return OrderServiceResult.Fail("Ödeme yöntemi bulunamadı.");
        }

        var totalAmount = order.Items.Where(i => i.Status == OrderItemStatus.Active).Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = order.Payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);

        if (paidAmount + amount > totalAmount)
        {
            return OrderServiceResult.Fail($"Ödeme toplam tutarı aşamaz. Kalan: {totalAmount - paidAmount:N2} ₺.");
        }

        var payment = new Payment
        {
            OrderId = orderId,
            PaymentMethodId = paymentMethodId,
            Amount = amount,
            PaidAt = _clock.Now
        };
        _db.Payments.Add(payment);

        // Mode (a) — payment by SELECTED ITEM UNITS: validate against remaining units,
        // record one PaymentAllocation per item and advance PaidQuantity. The amount
        // must equal the allocation sum so the money model (§5.3/§5.4) stays coherent.
        if (allocations is { Count: > 0 })
        {
            // VALIDATE everything first, MUTATE only after: a failed validation must
            // not leave half-advanced PaidQuantity values in the tracked context.
            // PaidQuantity/PaymentAllocation are written ONLY here (the "Ödeme Al"
            // flow) — unit selection in the modal is purely client-side.
            decimal allocSum = 0;
            var resolved = new List<(OrderItem Item, int Quantity)>();
            foreach (var alloc in allocations)
            {
                if (alloc.Quantity < 1)
                {
                    return OrderServiceResult.Fail("Dağıtım adedi en az 1 olmalıdır.");
                }

                var item = order.Items.FirstOrDefault(i => i.Id == alloc.OrderItemId && i.Status == OrderItemStatus.Active);
                if (item is null)
                {
                    return OrderServiceResult.Fail("Seçilen kalem bulunamadı.");
                }

                var remaining = item.Quantity - item.PaidQuantity - resolved.Where(r => r.Item.Id == item.Id).Sum(r => r.Quantity);
                if (alloc.Quantity > remaining)
                {
                    return OrderServiceResult.Fail($"'{alloc.OrderItemId}' kaleminde kalan adet {remaining}; {alloc.Quantity} adet seçilemez.");
                }

                allocSum += alloc.Quantity * item.UnitPriceAtSale;
                resolved.Add((item, alloc.Quantity));
            }

            if (allocSum != amount)
            {
                return OrderServiceResult.Fail($"Ödeme tutarı ({amount:N2} ₺) seçili kalemlerin toplamına ({allocSum:N2} ₺) eşit olmalıdır.");
            }

            foreach (var (item, quantity) in resolved)
            {
                item.PaidQuantity += quantity;
                _db.PaymentAllocations.Add(new PaymentAllocation
                {
                    Payment = payment,
                    OrderItemId = item.Id,
                    Quantity = quantity
                });
            }
        }

        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<OrderServiceResult> RemovePaymentAsync(int paymentId, string? reason)
    {
        // No reason is required for payment deletion (only ITEM cancellation keeps
        // the mandatory min-5-char reason, §5.6). A reason is stored if provided.
        var payment = await _db.Payments
            .Include(p => p.Order)
            .Include(p => p.Allocations).ThenInclude(a => a.OrderItem)
            .FirstOrDefaultAsync(p => p.Id == paymentId);
        if (payment is null)
        {
            return OrderServiceResult.Fail("Ödeme bulunamadı.");
        }

        if (payment.Order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlerdeki ödemeler silinebilir.");
        }

        var orderId = payment.OrderId;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // REFUND: give every allocated unit back to its item, then drop the
        // allocation rows. Items whose remaining count returns above 0 lose
        // their strike-through automatically (PaidQuantity-based rule).
        RefundAllocations(payment);

        // Soft delete: kept for the deleted-payments report; excluded from PaidAmount
        // and statistics by the global query filter.
        payment.IsDeleted = true;
        payment.DeletedAt = _clock.Now;
        payment.DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    /// <summary>Returns allocated units to their items and deletes the allocation rows (payment.Allocations must be loaded).</summary>
    private void RefundAllocations(Payment payment)
    {
        foreach (var alloc in payment.Allocations.ToList())
        {
            alloc.OrderItem.PaidQuantity = Math.Max(0, alloc.OrderItem.PaidQuantity - alloc.Quantity);
            _db.PaymentAllocations.Remove(alloc);
        }
        payment.Allocations.Clear();
    }

    public async Task<OrderServiceResult> TransferOrderAsync(int orderId, int targetTableId)
    {
        var sourceOrder = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (sourceOrder is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (sourceOrder.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişler transfer edilebilir.");
        }

        if (sourceOrder.TableId == targetTableId)
        {
            return OrderServiceResult.Fail("Hedef masa mevcut masa ile aynı olamaz.");
        }

        var targetTable = await _db.Tables.FirstOrDefaultAsync(t => t.Id == targetTableId);
        if (targetTable is null)
        {
            return OrderServiceResult.Fail("Hedef masa bulunamadı.");
        }

        var targetOrder = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.TableId == targetTableId && o.Status == OrderStatus.Open);

        var now = _clock.Now;

        if (targetOrder is null)
        {
            sourceOrder.TableId = targetTableId;
        }
        else
        {
            // PaidQuantity travels with each item, and PaymentAllocations reference
            // PaymentId/OrderItemId directly, so reassigning the parents keeps the
            // unit-payment bookkeeping consistent without touching allocation rows.
            foreach (var item in sourceOrder.Items)
            {
                item.OrderId = targetOrder.Id;
            }

            foreach (var payment in sourceOrder.Payments)
            {
                payment.OrderId = targetOrder.Id;
            }

            if (string.IsNullOrWhiteSpace(targetOrder.Name) && !string.IsNullOrWhiteSpace(sourceOrder.Name))
            {
                targetOrder.Name = sourceOrder.Name;
            }

            sourceOrder.Status = OrderStatus.Merged;
            sourceOrder.MergedIntoOrderId = targetOrder.Id;
            sourceOrder.ClosedAt = now;
        }

        await _db.SaveChangesAsync();

        var resultOrderId = targetOrder?.Id ?? sourceOrder.Id;
        return OrderServiceResult.Ok((await GetOrderAsync(resultOrderId))!);
    }

    public async Task<OrderServiceResult> CloseOrderAsync(int orderId)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sipariş zaten kapalı.");
        }

        var totalAmount = order.Items.Where(i => i.Status == OrderItemStatus.Active).Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = order.Payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);

        if (paidAmount != totalAmount)
        {
            return OrderServiceResult.Fail("Kapatmadan önce kalan tutar ödenmelidir.");
        }

        order.Status = OrderStatus.Closed;
        order.ClosedAt = _clock.Now;
        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<List<ProductPickerGroupDto>> GetProductPickerAsync()
    {
        // DisplayOrder (drag & drop, §10) drives both category and product ordering.
        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .OrderBy(p => p.Category.DisplayOrder).ThenBy(p => p.Category.Name)
            .ThenBy(p => p.DisplayOrder).ThenBy(p => p.Name)
            .ToListAsync();

        var groups = new List<ProductPickerGroupDto>();

        // "★ Favoriler" = manually starred products (IsStarred), not best-sellers.
        var favorites = products
            .Where(p => p.IsStarred)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
            .Select(ToPickerItem)
            .ToList();

        if (favorites.Count > 0)
        {
            groups.Add(new ProductPickerGroupDto { GroupName = "★ Favoriler", Products = favorites });
        }

        // Group by CategoryId, NOT by the Category entity: AsNoTracking materializes a
        // separate Category instance per product, so reference-equality grouping would
        // yield one group (and one category card) per PRODUCT.
        foreach (var categoryGroup in products
            .GroupBy(p => p.CategoryId)
            .OrderBy(g => g.First().Category.DisplayOrder).ThenBy(g => g.First().Category.Name))
        {
            var category = categoryGroup.First().Category;
            groups.Add(new ProductPickerGroupDto
            {
                GroupName = category.Name,
                Color = category.Color,
                Products = categoryGroup.Select(ToPickerItem).ToList()
            });
        }

        return groups;
    }

    public async Task<OrderServiceResult> SaveDraftAsync(int tableId, string? name, List<DraftItemDto> items)
    {
        if (items is null || items.Count == 0)
        {
            return OrderServiceResult.Fail("Kaydedilecek ürün yok.");
        }

        if (items.Any(i => i.Quantity < 1))
        {
            return OrderServiceResult.Fail("Adet en az 1 olmalıdır.");
        }

        var table = await _db.Tables.FirstOrDefaultAsync(t => t.Id == tableId);
        if (table is null)
        {
            return OrderServiceResult.Fail("Masa bulunamadı.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var order = await _db.Orders.FirstOrDefaultAsync(o => o.TableId == tableId && o.Status == OrderStatus.Open);
        var now = _clock.Now;

        if (order is null)
        {
            order = new Order
            {
                TableId = tableId,
                Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
                Status = OrderStatus.Open,
                OpenedAt = now
            };
            _db.Orders.Add(order);
        }

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        foreach (var draft in items)
        {
            if (!products.TryGetValue(draft.ProductId, out var product))
            {
                return OrderServiceResult.Fail("Ürün bulunamadı.");
            }

            if (product.TrackStock && draft.Quantity > product.StockQuantity)
            {
                return OrderServiceResult.Fail($"'{product.Name}' için yetersiz stok. Kalan stok: {product.StockQuantity}.");
            }

            var item = new OrderItem
            {
                Order = order,
                ProductId = product.Id,
                Quantity = draft.Quantity,
                UnitPriceAtSale = product.Price,
                Status = OrderItemStatus.Active,
                CreatedAt = now
            };
            _db.OrderItems.Add(item);

            if (product.TrackStock)
            {
                var newStock = product.StockQuantity - draft.Quantity;
                product.StockQuantity = newStock;
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id,
                    ChangeQuantity = -draft.Quantity,
                    Reason = StockReason.OrderSale,
                    ResultingStock = newStock,
                    RelatedOrderItem = item,
                    CreatedAt = now
                });
            }
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(order.Id))!);
    }

    public async Task<List<ClosedOrderListItemDto>> GetClosedOrdersAsync(DateTime from, DateTime to)
    {
        var editThreshold = _clock.Now.AddDays(-7);

        return await _db.Orders
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(o => o.Status == OrderStatus.Closed && o.ClosedAt >= from && o.ClosedAt <= to)
            .OrderByDescending(o => o.ClosedAt)
            .Select(o => new ClosedOrderListItemDto
            {
                Id = o.Id,
                Name = o.Name,
                TableName = o.Table.Name,
                ClosedAt = o.ClosedAt!.Value,
                LastEditedAt = o.LastEditedAt,
                TotalAmount = o.Items
                    .Where(i => i.Status == OrderItemStatus.Active)
                    .Sum(i => (decimal?)(i.Quantity * i.UnitPriceAtSale)) ?? 0m,
                PaymentMethods = o.Payments
                    .Select(p => p.PaymentMethod.Name)
                    .Distinct()
                    .ToList(),
                IsEditable = o.ClosedAt >= editThreshold
            })
            .ToListAsync();
    }

    public async Task<OrderServiceResult> SaveClosedOrderEditAsync(ClosedOrderEditRequest request)
    {
        var order = await _db.Orders
            .IgnoreQueryFilters()
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Payments).ThenInclude(p => p.Allocations).ThenInclude(a => a.OrderItem)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId);

        if (order is null)
        {
            return OrderServiceResult.Fail("Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Closed)
        {
            return OrderServiceResult.Fail("Sadece kapalı siparişler düzeltilebilir.");
        }

        if (order.ClosedAt < _clock.Now.AddDays(-7))
        {
            return OrderServiceResult.Fail("Yalnızca son 7 gün içinde kapatılan siparişler düzenlenebilir.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var now = _clock.Now;

        // 0) Add items (correction may add missing items; price frozen at current price, stock rules apply)
        foreach (var draft in request.AddItems ?? new List<DraftItemDto>())
        {
            if (draft.Quantity < 1)
            {
                return OrderServiceResult.Fail("Adet en az 1 olmalıdır.");
            }

            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == draft.ProductId);
            if (product is null)
            {
                return OrderServiceResult.Fail("Eklenecek ürün bulunamadı.");
            }

            if (product.TrackStock && draft.Quantity > product.StockQuantity)
            {
                return OrderServiceResult.Fail($"'{product.Name}' için yetersiz stok. Kalan stok: {product.StockQuantity}.");
            }

            var newItem = new OrderItem
            {
                OrderId = order.Id,
                ProductId = product.Id,
                Quantity = draft.Quantity,
                UnitPriceAtSale = product.Price,
                Status = OrderItemStatus.Active,
                CreatedAt = now
            };
            _db.OrderItems.Add(newItem);
            order.Items.Add(newItem);

            if (product.TrackStock)
            {
                var newStock = product.StockQuantity - draft.Quantity;
                product.StockQuantity = newStock;
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id,
                    ChangeQuantity = -draft.Quantity,
                    Reason = StockReason.OrderSale,
                    ResultingStock = newStock,
                    RelatedOrderItem = newItem,
                    CreatedAt = now
                });
            }
        }

        // 1) Cancel items (reason required, min 5 chars — §5.6)
        foreach (var cancel in request.CancelItems ?? new List<CancelItemDraftDto>())
        {
            if (string.IsNullOrWhiteSpace(cancel.Reason) || cancel.Reason.Trim().Length < 5)
            {
                return OrderServiceResult.Fail("İptal açıklaması zorunludur (en az 5 karakter).");
            }

            var item = order.Items.FirstOrDefault(i => i.Id == cancel.OrderItemId);
            if (item is null)
            {
                return OrderServiceResult.Fail("İptal edilecek kalem bulunamadı.");
            }

            if (item.Status != OrderItemStatus.Active)
            {
                continue;
            }

            if (item.PaidQuantity > 0)
            {
                return OrderServiceResult.Fail($"'{item.Product.Name}' kaleminin {item.PaidQuantity} adedi ödenmiş. İptal için önce ilgili ödemeyi silin.");
            }

            item.Status = OrderItemStatus.Cancelled;
            item.CancelledAt = now;
            item.CancelReason = cancel.Reason.Trim();

            if (item.Product.TrackStock)
            {
                var newStock = item.Product.StockQuantity + item.Quantity;
                item.Product.StockQuantity = newStock;
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = item.ProductId,
                    ChangeQuantity = item.Quantity,
                    Reason = StockReason.OrderCancelRestore,
                    ResultingStock = newStock,
                    RelatedOrderItemId = item.Id,
                    CreatedAt = now
                });
            }
        }

        // 2) Remove payments (NO reason required; soft delete for the report)
        foreach (var remove in request.RemovePayments ?? new List<RemovePaymentDraftDto>())
        {
            var payment = order.Payments.FirstOrDefault(p => p.Id == remove.PaymentId);
            if (payment is null)
            {
                return OrderServiceResult.Fail("Silinecek ödeme bulunamadı.");
            }

            // REFUND the allocated units before soft-deleting (strike-through lifts
            // automatically once remaining > 0 again).
            RefundAllocations(payment);

            // Soft delete ONLY — do not remove from the tracked navigation collection:
            // that would sever the required Order↔Payment relationship and make EF try
            // to null the non-nullable OrderId FK. The Paid == Total check below
            // excludes IsDeleted rows instead.
            payment.IsDeleted = true;
            payment.DeletedAt = now;
            payment.DeleteReason = string.IsNullOrWhiteSpace(remove.Reason) ? null : remove.Reason.Trim();
        }

        // 3) Change payment methods
        var validMethodIds = await _db.PaymentMethods.IgnoreQueryFilters().Select(pm => pm.Id).ToListAsync();
        foreach (var change in request.ChangePaymentMethods ?? new List<ChangePaymentMethodDto>())
        {
            var payment = order.Payments.FirstOrDefault(p => p.Id == change.PaymentId && !p.IsDeleted);
            if (payment is null)
            {
                return OrderServiceResult.Fail("Yöntemi değiştirilecek ödeme bulunamadı.");
            }

            if (!validMethodIds.Contains(change.PaymentMethodId))
            {
                return OrderServiceResult.Fail("Ödeme yöntemi bulunamadı.");
            }

            payment.PaymentMethodId = change.PaymentMethodId;
        }

        // 4) Add payments
        foreach (var add in request.AddPayments ?? new List<AddPaymentDraftDto>())
        {
            if (add.Amount <= 0)
            {
                return OrderServiceResult.Fail("Ödeme tutarı 0'dan büyük olmalıdır.");
            }

            if (!validMethodIds.Contains(add.PaymentMethodId))
            {
                return OrderServiceResult.Fail("Ödeme yöntemi bulunamadı.");
            }

            var payment = new Payment
            {
                OrderId = order.Id,
                PaymentMethodId = add.PaymentMethodId,
                Amount = add.Amount,
                PaidAt = now
            };
            _db.Payments.Add(payment);
            order.Payments.Add(payment);

            // Same unit-allocation rules as the live AddPayment (mode a).
            if (add.Allocations is { Count: > 0 })
            {
                decimal allocSum = 0;
                foreach (var alloc in add.Allocations)
                {
                    if (alloc.Quantity < 1)
                    {
                        return OrderServiceResult.Fail("Dağıtım adedi en az 1 olmalıdır.");
                    }

                    var item = order.Items.FirstOrDefault(i => i.Id == alloc.OrderItemId && i.Status == OrderItemStatus.Active);
                    if (item is null)
                    {
                        return OrderServiceResult.Fail("Seçilen kalem bulunamadı.");
                    }

                    var remaining = item.Quantity - item.PaidQuantity;
                    if (alloc.Quantity > remaining)
                    {
                        return OrderServiceResult.Fail($"'{item.Product.Name}' kaleminde kalan adet {remaining}; {alloc.Quantity} adet seçilemez.");
                    }

                    item.PaidQuantity += alloc.Quantity;
                    allocSum += alloc.Quantity * item.UnitPriceAtSale;
                    _db.PaymentAllocations.Add(new PaymentAllocation
                    {
                        Payment = payment,
                        OrderItemId = item.Id,
                        Quantity = alloc.Quantity
                    });
                }

                if (allocSum != add.Amount)
                {
                    return OrderServiceResult.Fail($"Ödeme tutarı ({add.Amount:N2} ₺) seçili kalemlerin toplamına ({allocSum:N2} ₺) eşit olmalıdır.");
                }
            }
        }

        // Final invariant: order stays Closed, so PaidAmount must equal TotalAmount (§5.4 + §5.5).
        // Soft-deleted payments (including ones just marked above) never count.
        var totalAmount = order.Items.Where(i => i.Status == OrderItemStatus.Active).Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = order.Payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);

        if (paidAmount != totalAmount)
        {
            return OrderServiceResult.Fail($"Düzeltme sonunda Ödenen ({paidAmount:N2} ₺) Toplam'a ({totalAmount:N2} ₺) eşit olmalıdır.");
        }

        order.LastEditedAt = now;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(order.Id))!);
    }

    private static ProductPickerItemDto ToPickerItem(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Price = p.Price,
        TrackStock = p.TrackStock,
        StockQuantity = p.StockQuantity,
        Color = p.Color ?? p.Category.Color
    };

    private async Task<Order?> LoadOrderAsync(int orderId)
    {
        // Same loading pattern as GetActiveOrderForTableAsync: ignore soft-delete
        // filters so historical Product/PaymentMethod navigations hydrate, while the
        // filtered include keeps deleted payments out of the DTO.
        // AsNoTracking for the same reason as GetActiveOrderForTableAsync: the DTO map
        // must see exactly the queried graph, immune to tracker fix-up artifacts.
        return await _db.Orders
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.Id == orderId);
    }

    private static OrderDetailsDto MapToDto(Order order)
    {
        var activeItems = order.Items.Where(i => i.Status == OrderItemStatus.Active).ToList();
        var totalAmount = activeItems.Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = order.Payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);

        return new OrderDetailsDto
        {
            Id = order.Id,
            Name = order.Name,
            TableId = order.TableId,
            TableName = order.Table.Name,
            Status = order.Status,
            OpenedAt = order.OpenedAt,
            ClosedAt = order.ClosedAt,
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            RemainingAmount = totalAmount - paidAmount,
            Items = order.Items
                .OrderBy(i => i.CreatedAt)
                .Select(i => new OrderItemDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    Quantity = i.Quantity,
                    UnitPriceAtSale = i.UnitPriceAtSale,
                    LineTotal = i.Quantity * i.UnitPriceAtSale,
                    PaidQuantity = i.PaidQuantity,
                    Status = i.Status,
                    CreatedAt = i.CreatedAt
                })
                .ToList(),
            Payments = order.Payments
                .Where(p => !p.IsDeleted)   // defensive: never map soft-deleted payments
                .OrderBy(p => p.PaidAt)
                .Select(p => new PaymentDto
                {
                    Id = p.Id,
                    PaymentMethodId = p.PaymentMethodId,
                    PaymentMethodName = p.PaymentMethod.Name,
                    Amount = p.Amount,
                    PaidAt = p.PaidAt,
                    IsDiscount = p.PaymentMethod.IsSystem
                })
                .ToList()
        };
    }
}
