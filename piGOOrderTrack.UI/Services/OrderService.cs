using Microsoft.EntityFrameworkCore;
using piGOOrderTrack.UI.Data;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Services;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _db;
    private readonly IStatisticsService _statisticsService;

    public OrderService(ApplicationDbContext db, IStatisticsService statisticsService)
    {
        _db = db;
        _statisticsService = statisticsService;
    }

    public async Task<OrderDetailsDto?> GetOrderAsync(int orderId)
    {
        var order = await LoadOrderAsync(orderId);
        return order is null ? null : MapToDto(order);
    }

    public async Task<OrderDetailsDto?> GetActiveOrderForTableAsync(int tableId)
    {
        var order = await _db.Orders
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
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
            OpenedAt = DateTime.UtcNow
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

        var now = DateTime.UtcNow;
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

    public async Task<OrderServiceResult> CancelItemAsync(int orderItemId)
    {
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

        var lineTotal = item.Quantity * item.UnitPriceAtSale;
        var totalAmount = item.Order.Items.Where(i => i.Status == OrderItemStatus.Active).Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = item.Order.Payments.Sum(p => p.Amount);

        if (paidAmount > totalAmount - lineTotal)
        {
            return OrderServiceResult.Fail("Bu kalem iptal edilirse ödenen tutar toplam tutarı aşar. Önce ödeme(ler)i silin.");
        }

        var now = DateTime.UtcNow;
        item.Status = OrderItemStatus.Cancelled;
        item.CancelledAt = now;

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

    public async Task<OrderServiceResult> AddPaymentAsync(int orderId, int paymentMethodId, decimal amount)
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
        var paidAmount = order.Payments.Sum(p => p.Amount);

        if (paidAmount + amount > totalAmount)
        {
            return OrderServiceResult.Fail($"Ödeme toplam tutarı aşamaz. Kalan: {totalAmount - paidAmount:N2} ₺.");
        }

        _db.Payments.Add(new Payment
        {
            OrderId = orderId,
            PaymentMethodId = paymentMethodId,
            Amount = amount,
            PaidAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<OrderServiceResult> RemovePaymentAsync(int paymentId)
    {
        var payment = await _db.Payments.Include(p => p.Order).FirstOrDefaultAsync(p => p.Id == paymentId);
        if (payment is null)
        {
            return OrderServiceResult.Fail("Ödeme bulunamadı.");
        }

        if (payment.Order.Status != OrderStatus.Open)
        {
            return OrderServiceResult.Fail("Sadece açık siparişlerdeki ödemeler silinebilir.");
        }

        var orderId = payment.OrderId;
        _db.Payments.Remove(payment);
        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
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

        var now = DateTime.UtcNow;

        if (targetOrder is null)
        {
            sourceOrder.TableId = targetTableId;
        }
        else
        {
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
        var paidAmount = order.Payments.Sum(p => p.Amount);

        if (paidAmount != totalAmount)
        {
            return OrderServiceResult.Fail("Kapatmadan önce kalan tutar ödenmelidir.");
        }

        order.Status = OrderStatus.Closed;
        order.ClosedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return OrderServiceResult.Ok((await GetOrderAsync(orderId))!);
    }

    public async Task<List<ProductPickerGroupDto>> GetProductPickerAsync()
    {
        var topProductIds = await _statisticsService.GetTopProductIdsAsync(12);

        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .OrderBy(p => p.Category.Name).ThenBy(p => p.Name)
            .ToListAsync();

        var groups = new List<ProductPickerGroupDto>();

        if (topProductIds.Count > 0)
        {
            var favorites = products
                .Where(p => topProductIds.Contains(p.Id))
                .OrderBy(p => topProductIds.IndexOf(p.Id))
                .Select(ToPickerItem)
                .ToList();

            if (favorites.Count > 0)
            {
                groups.Add(new ProductPickerGroupDto { GroupName = "Favoriler", Products = favorites });
            }
        }

        foreach (var categoryGroup in products.GroupBy(p => p.Category.Name).OrderBy(g => g.Key))
        {
            groups.Add(new ProductPickerGroupDto
            {
                GroupName = categoryGroup.Key,
                Products = categoryGroup.Select(ToPickerItem).ToList()
            });
        }

        return groups;
    }

    public async Task<List<TableBoardRegionDto>> GetTableBoardAsync()
    {
        var tables = await _db.Tables
            .AsNoTracking()
            .Include(t => t.Region)
            .OrderBy(t => t.Region.Name).ThenBy(t => t.Name)
            .ToListAsync();

        var openOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Status == OrderStatus.Open)
            .Select(o => new { o.Id, o.TableId })
            .ToListAsync();

        var openOrderByTable = openOrders.ToDictionary(o => o.TableId, o => o.Id);

        return tables
            .GroupBy(t => t.Region.Name)
            .Select(g => new TableBoardRegionDto
            {
                RegionName = g.Key,
                Tables = g.Select(t => new TableBoardItemDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    IsOccupied = openOrderByTable.ContainsKey(t.Id),
                    OpenOrderId = openOrderByTable.TryGetValue(t.Id, out var orderId) ? orderId : null
                }).ToList()
            })
            .ToList();
    }

    private static ProductPickerItemDto ToPickerItem(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Price = p.Price,
        TrackStock = p.TrackStock,
        StockQuantity = p.StockQuantity
    };

    private async Task<Order?> LoadOrderAsync(int orderId)
    {
        return await _db.Orders
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.Id == orderId);
    }

    private static OrderDetailsDto MapToDto(Order order)
    {
        var activeItems = order.Items.Where(i => i.Status == OrderItemStatus.Active).ToList();
        var totalAmount = activeItems.Sum(i => i.Quantity * i.UnitPriceAtSale);
        var paidAmount = order.Payments.Sum(p => p.Amount);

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
                    Status = i.Status,
                    CreatedAt = i.CreatedAt
                })
                .ToList(),
            Payments = order.Payments
                .OrderBy(p => p.PaidAt)
                .Select(p => new PaymentDto
                {
                    Id = p.Id,
                    PaymentMethodId = p.PaymentMethodId,
                    PaymentMethodName = p.PaymentMethod.Name,
                    Amount = p.Amount,
                    PaidAt = p.PaidAt
                })
                .ToList()
        };
    }
}
