# CLAUDE.md — Cafe Order & Statistics Management System

> **For Claude Code.** This is the authoritative build specification (English). A Turkish translation exists in `CLAUDE.tr.md` for the project owner; this file is the canonical one to keep at the repository root.

---

## 1. Project Overview

A single-tenant cafe management web application. One admin manages categories, products, regions, tables, orders, payments, and views visual sales statistics. Accessed from desktop and mobile browsers (responsive). Hosted on a Plesk server.

**Core principle:** Fast performance and visually rich statistics are the top priorities. Keep the architecture simple — do not add any feature the requirements below don't call for.

---

## 2. Tech Stack

| Layer | Choice |
|---|---|
| Architecture | **Single MVC project**, layered by folders (Controllers → Services → EF). No repository/UoW, no separate class libraries. |
| Framework | ASP.NET Core MVC, **.NET 9** |
| ORM | Entity Framework Core 9, **code-first migrations** (DbContext used directly in services) |
| Database | Microsoft SQL Server |
| Auth | ASP.NET Core Identity (cookie auth) |
| Mapping | **Mapster** (entity ↔ ViewModel/DTO) |
| Validation | DataAnnotations on ViewModels |
| Frontend | Razor Views + **Bootstrap 5** (responsive, mobile-first) — **self-hosted** in `wwwroot/lib` |
| Interactivity | **Vanilla JS `fetch` (AJAX)** for the order screen + dashboard JSON endpoints |
| Charts | **Chart.js** — **self-hosted** in `wwwroot/lib` (vendored `chart.umd.min.js`, no CDN) |
| Heatmap | **Plain CSS Grid + color shading** (NO chartjs-chart-matrix plugin) |
| Confirmations | SweetAlert2 (optional) — **self-hosted** in `wwwroot/lib` if used |
| Hosting | Plesk (IIS / ASP.NET Core Module) |

**Explicitly NOT used:** multi-tenancy, SignalR, PWA/service workers, real-time updates, tax/VAT calculation, multi-currency. Currency is Turkish Lira (₺), tax-free, simple decimals.

**Client assets are self-hosted, not CDN.** Vendor Bootstrap (CSS + JS), Chart.js, and SweetAlert2 (if used) as static files under `wwwroot/lib/<name>/` and reference them with local `~/lib/...` paths. No runtime dependency on any external CDN — everything ships in the published output and works on a closed/offline network. Pin exact versions (don't track "latest").

---

## 3. Core Features

1. **Category CRUD** — name (soft delete). A product belongs to exactly one category.
2. **Product CRUD** — name, price, **category (required)**, and **optional stock tracking** (a per-product toggle). For stock-tracked products, stock follow-up (current quantity + movement history) appears in the product **details** view.
3. **Region CRUD** — a region groups tables (soft delete).
4. **Table CRUD** — each table belongs to a region (soft delete).
5. **Order management** — a table holds one active order; an order may have a **name**; add product line-items (from a **category-grouped picker with a "Favorites" group of best-sellers**), cancel items, take payments, **transfer the order to another table (merging into that table's order if it already has one)**, and close the order.
6. **Payment Method CRUD** — e.g. Cash, Credit Card (soft delete).
7. **Statistics dashboard** — visual charts (Chart.js) + a day×hour heatmap (CSS grid), **filterable by category**.

---

## 4. Domain Model

### Relationships
```
Category (1) ──────< (N) Product
Product  (1) ──────< (N) StockMovement   // only meaningful when Product.TrackStock == true
Region   (1) ──────< (N) Table
Table    (1) ──────< (N) Order           // over time; at most ONE Open order per table at a time
Order    (1) ──────< (N) OrderItem ──> (1) Product
Order    (1) ──────< (N) Payment   ──> (1) PaymentMethod
```

> **Important:** There is **no link** between OrderItem and Payment. Payments are amount-based only. The system never tracks which product was paid by which method, and produces no statistic crossing the two.

### Entities

**ApplicationUser : IdentityUser** — the single admin account.

**Category**
```
Id (int, PK)
Name (string, required)
IsDeleted (bool, default false)   // soft delete
CreatedAt, UpdatedAt (DateTime)
Products (ICollection<Product>)
```

**Product**
```
Id (int, PK)
Name (string, required)
Price (decimal(18,2), required)
CategoryId (int, FK -> Category, REQUIRED)
TrackStock (bool, default false)  // per-product stock-tracking toggle (the "separate button")
StockQuantity (int, default 0)    // current stock; only meaningful/used when TrackStock == true
IsDeleted (bool, default false)   // soft delete
CreatedAt, UpdatedAt (DateTime)
Category (Category)
OrderItems (ICollection<OrderItem>)
StockMovements (ICollection<StockMovement>)
```

**StockMovement** — the audit trail shown in the product details "stock tracking" section. Rows are created only for stock-tracked products.
```
Id (int, PK)
ProductId (int, FK -> Product)
ChangeQuantity (int)              // negative = decrease (sale), positive = increase (restock/restore)
Reason (enum StockReason { InitialStock = 0, OrderSale = 1, OrderCancelRestore = 2, ManualAdjustment = 3 })
ResultingStock (int)             // stock snapshot AFTER applying this movement (for easy display)
RelatedOrderItemId (int?, FK -> OrderItem, nullable)  // set for OrderSale / OrderCancelRestore
Note (string?, optional)         // free text, mainly for ManualAdjustment
CreatedAt (DateTime)
Product (Product)
```

**Region**
```
Id (int, PK)
Name (string, required)
IsDeleted (bool, default false)
CreatedAt, UpdatedAt (DateTime)
Tables (ICollection<Table>)
```

**Table**
```
Id (int, PK)
Name (string, required)           // table label/number, e.g. "A1", "5"
RegionId (int, FK -> Region)
IsDeleted (bool, default false)
CreatedAt, UpdatedAt (DateTime)
Region (Region)
Orders (ICollection<Order>)
// Active order = the Order with Status == Open (at most one)
```

**PaymentMethod**
```
Id (int, PK)
Name (string, required)           // "Nakit", "Kredi Kartı", ...
IsDeleted (bool, default false)
CreatedAt, UpdatedAt (DateTime)
Payments (ICollection<Payment>)
```

**Order**
```
Id (int, PK)
Name (string?, optional)          // free-text label for the order (e.g. customer name)
TableId (int, FK -> Table)        // current table; changes on transfer
Status (enum OrderStatus { Open = 0, Closed = 1, Merged = 2 })
MergedIntoOrderId (int?, FK -> Order, nullable)  // set when this order was merged into another (audit)
OpenedAt (DateTime)
ClosedAt (DateTime?, null while Open)  // terminal timestamp: stamped on Close AND on Merge
Table (Table)
MergedIntoOrder (Order?)
Items (ICollection<OrderItem>)
Payments (ICollection<Payment>)

// Computed (not stored; calculated in service/query):
//   TotalAmount = SUM(Items where Status == Active : Quantity * UnitPriceAtSale)
//   PaidAmount  = SUM(Payments : Amount)
//   RemainingAmount = TotalAmount - PaidAmount
```

**OrderItem**
```
Id (int, PK)
OrderId (int, FK -> Order)
ProductId (int, FK -> Product)
Quantity (int, >= 1)
UnitPriceAtSale (decimal(18,2))   // FROZEN copy of Product.Price at the moment the item is added
Status (enum OrderItemStatus { Active = 0, Cancelled = 1 })
CreatedAt (DateTime)              // *** the moment the product was ordered — primary stats timestamp ***
CancelledAt (DateTime?)
Order (Order)
Product (Product)

// LineTotal = Quantity * UnitPriceAtSale (counts toward order total only if Status == Active)
```

> **Note:** There is no per-item "Paid" status. Because payments are amount-based at the order level, an item is only ever **Active** or **Cancelled**.

**Payment**
```
Id (int, PK)
OrderId (int, FK -> Order)
PaymentMethodId (int, FK -> PaymentMethod)
Amount (decimal(18,2), > 0)
PaidAt (DateTime)
Order (Order)
PaymentMethod (PaymentMethod)
```

Four timestamps drive the analyses: `OrderItem.CreatedAt`, `Order.OpenedAt`, `Order.ClosedAt`, `Payment.PaidAt`. The **product-ordered time** (`OrderItem.CreatedAt`) is the basis for sales-time statistics (see §6).

---

## 5. Business Rules ⚠️ CRITICAL

These rules are the heart of correctness. Implement them in a centralized **OrderService**, not scattered across controllers.

### 5.1 One active order per table
A table has at most one order with `Status == Open` at any time. Opening an order requires the table to have no Open order. When an order is Closed, the table immediately becomes free to receive a new order.

### 5.2 Order total
`TotalAmount = SUM(LineTotal)` over **non-cancelled** items only. Cancelled items contribute 0 to the total but are retained in the database.

### 5.3 Payments are amount-based (partial allowed)
Multiple payments per order are allowed (e.g. 50 ₺ Cash + 30 ₺ Card). Each payment records an amount and a method only.

### 5.4 No-overpayment invariant ⚠️
**At all times: `PaidAmount ≤ TotalAmount`.** Overpayment is never allowed.

- **Adding a payment** of amount `X`: allowed only if `PaidAmount + X ≤ TotalAmount`. Otherwise reject.
- **Cancelling an item**: allowed only if after cancellation `PaidAmount ≤ TotalAmount − LineTotal(item)`. In other words, you cannot cancel an item if doing so would drop the order total below the amount already paid. To cancel in that situation, the user must first **delete payment(s)** to lower PaidAmount, then cancel.

### 5.5 Closing an order
An order can be closed only when **`PaidAmount == TotalAmount`** (fully covered). This includes the all-cancelled case where `TotalAmount == 0` and `PaidAmount == 0` (closed with no payment).

- **No partial closure** — closing with `RemainingAmount > 0` is rejected.
- **No auto-close** — even when fully covered, the order stays Open until the admin presses Close. The Close action must be **disabled/blocked** unless `RemainingAmount == 0`.
- Closing stamps `ClosedAt`. The closing time is independent of the items' ordered times (which drive statistics).

### 5.6 Cancellation
Cancellation is at the **item level**. Cancelling sets `Status = Cancelled`, stamps `CancelledAt`, and removes the item's amount from the total. Cancelled items are never deleted — they are kept for statistics. (If the product is stock-tracked, cancelling also restores stock — see §5.12.)

### 5.7 Soft delete everywhere
Category, Region, Table, Product, and PaymentMethod use `IsDeleted` (soft delete). The CRUD "delete" action sets `IsDeleted = true`; it never removes the row, so historical orders and statistics stay intact. Deleted tables' statistics are preserved.

### 5.8 Price freezing
`OrderItem.UnitPriceAtSale` is copied from `Product.Price` when the item is added and never changes afterward, so later price edits don't corrupt past revenue.

### 5.9 Order name
An order may carry an optional free-text `Name` (e.g. a customer name or label). It can be set when opening the order and edited while the order is Open. It is purely descriptive and does not affect totals, payments, or closing.

### 5.10 Transfer / merge order between tables
An **Open** order can be transferred from its current table to another table. The target table need **not** be free.

- Only an order with `Status == Open` can be transferred (source). The target must differ from the source's current table.
- The target table must not be soft-deleted.
- **Target is free (no Open order):** simple transfer — update the source order's `TableId` to the target. The source table becomes free; the target becomes occupied. Items, payments, name, stock, and all timestamps are unaffected.
- **Target is occupied (has an Open order):** **merge** the source order into the target's order:
  - Reassign **all** of the source order's `OrderItem`s to the target order (set their `OrderId` to the target). Each item keeps its `CreatedAt`, `UnitPriceAtSale`, `Status` (Active/Cancelled) — so statistics and price freezing are preserved. Cancelled items carry over too (nothing is lost).
  - Reassign **all** of the source order's `Payment`s to the target order.
  - The target keeps its own `Name` (if the target has none and the source has one, copy it over; otherwise the source name is dropped).
  - Mark the **source order** `Status = Merged`, set `MergedIntoOrderId` to the target's Id, and stamp `ClosedAt` (terminal time). The source's table becomes free. A `Merged` order is terminal (cannot be reopened, closed, or transferred again) and is **excluded from sales statistics** (item/payment-based stats are unaffected since its items/payments now live on the target).
  - **Invariant safety:** because each order individually satisfied `PaidAmount ≤ TotalAmount`, the merged order does too (sum of two valid states). Merging can never create an overpayment. Stock is unaffected (items were already decremented when added).

### 5.11 Product category
Every product belongs to **exactly one** category (`CategoryId` is required). A category must exist before a product referencing it can be created. Categories use soft delete: a soft-deleted category is hidden from the new/edit-product category picker but is retained so historical products and statistics keep their category. Statistics can be filtered by category (see §6).

The **order screen's product picker** presents selectable products **grouped by category**, plus a special virtual **"Favorites"** group (best-sellers) — see §6.5 and §10. "Favorites" is a computed quick-access group, **not** a real `Category`; products are never assigned to it and their real category is unchanged.

### 5.12 Stock tracking (per-product, optional)
Each product has a `TrackStock` flag, toggled by a **separate button/toggle** on the product create/edit form. Behavior:

- **TrackStock == false:** stock is ignored entirely. `StockQuantity` is unused, no stock checks, no `StockMovement` rows. The details view shows no stock section.
- **TrackStock == true:**
  - On creation (or when tracking is first enabled) an initial `StockQuantity` is set; write a `StockMovement` with `Reason = InitialStock`.
  - **Ordering** (adding an `OrderItem` of quantity `q`): decrement `StockQuantity` by `q` and write a `StockMovement` with `Reason = OrderSale`, `RelatedOrderItemId` set.
  - **Insufficient stock (default rule — confirm preference):** adding an item is **blocked** if `q > StockQuantity`; surface a clear message with the remaining quantity. (This can be relaxed to a non-blocking warning if preferred.)
  - **Cancelling** an `OrderItem` of a stock-tracked product: restore `StockQuantity` by `q` and write a `StockMovement` with `Reason = OrderCancelRestore`, `RelatedOrderItemId` set.
  - **Manual adjustment / restock:** the admin can change stock from the product **details** view; write a `StockMovement` with `Reason = ManualAdjustment` and an optional `Note`.
  - Every movement stores `ResultingStock` (post-change snapshot) so the details view can show a running history without recomputation.
- Stock is independent of payments and of order closing; it changes at item add (decrement) and item cancel (restore) time only, consistent with the order-time basis in §6.

### Worked example
> 300 ₺ order, 300 ₺ paid (not yet closed). Admin wants to cancel a 50 ₺ item → would make TotalAmount 250 ₺ < PaidAmount 300 ₺ → **blocked** (Rule 5.4). Admin must first delete ≥ 50 ₺ of payments, then cancel. Alternatively: cancel items down to 0 ₺ with no payment → order closes with 0 revenue and the cancelled items recorded. If a cancelled item's product is stock-tracked, its stock is restored on cancel.

---

## 6. Statistics & Dashboard

All aggregation runs **server-side** (LINQ/EF projections into DTOs); the controller sends ready JSON to Chart.js. No heavy client-side computation.

### 6.1 Time basis
Sales-time analyses (revenue over time, best-selling products, heatmap, cancellation breakdown, by-category breakdown) are keyed by **`OrderItem.CreatedAt`** — the moment each product was ordered, **not** the order's close time. Closing time (`ClosedAt`) is stored separately and is not the basis for these statistics.

- An item counts toward sales as soon as it is ordered (independent of whether the parent order is later closed), attributed to its `CreatedAt`.
- Payment-method distribution is the one exception: it is keyed by **`Payment.PaidAt`**, since it reflects amounts actually collected per method.

### 6.2 Charts (Chart.js)
- **Revenue over time** — line or bar; daily / weekly / monthly. Sum of **Active** items' `LineTotal`, bucketed by `OrderItem.CreatedAt`.
- **Best-selling products** — bar; by quantity and by revenue; bucketed by item ordered time.
- **Sales by category** — bar/pie; revenue and/or quantity grouped by the product's category (via `Product.CategoryId`). Enabled by §5.11.
- **Payment method distribution** — pie/doughnut; total amount collected per method (by `Payment.PaidAt`).
- **Cancellation statistics** — (a) total cancelled **amount** ("X ₺ of products cancelled") and (b) cancelled **products** breakdown (which product, how much/how many), bucketed by item ordered time. **Not** crossed with payment method.

### 6.3 Heatmap (CSS Grid)
A 7 (day-of-week) × 24 (hour) grid built with plain CSS Grid. Each of the 168 cells is shaded by intensity (order-item count or revenue, by `OrderItem.CreatedAt`) using a color ramp (light → dark). No charting plugin. Respects the active category filter.

### 6.4 Filters
Presets **Today / This Week / This Month** plus a **custom date range**. Filters can also narrow to specific **hours**, and to a **category** (all categories, or one/several specific categories). All charts and the heatmap respond to the active filters when requested. By default the heatmap shows the full day×hour grid across all categories.

### 6.5 Best-sellers (powers the order-screen "Favorites")
`StatisticsService` exposes a reusable **`GetTopProducts(n, window)`** that returns the top `n` products ranked by total sold quantity (sum of **Active** `OrderItem.Quantity`, bucketed by `OrderItem.CreatedAt`), excluding soft-deleted products. This single method powers both the **Best-selling products** chart (§6.2) and the order screen's **"Favorites"** quick-access group (§10).

- Suggested defaults for the Favorites group: `n = 12`, `window = all-time` (stable and predictable for a cafe). The window can be changed to recent (e.g. last 30 days) if current popularity is preferred.
- Note: `Merged` orders contribute nothing here — they hold no items (their items were reassigned to the target order). Any closed-order **listing** view (if added) should filter `Status == Closed` to avoid showing merged shells.

---

## 7. Authentication

Use **ASP.NET Core Identity** with cookie authentication, kept minimal:
- A single admin role; one **seeded** admin account (credentials from `appsettings` / seeding code, hashed by Identity).
- **Public route: only** `/Account/Login` (and logout). Everything else is `[Authorize]` (apply a global authorization filter / fallback policy).
- **No** self-registration, email confirmation, 2FA, password reset UI, or extra role infrastructure beyond the single admin.

---

## 8. Architecture & Project Structure

### 8.1 Architecture decisions
- **Single ASP.NET Core MVC project**, organized by folders — no separate class-library projects. Simplest to build, easiest to publish on Plesk, and ample for one admin.
- **Internal layering:** thin **Controllers** → **Services** (all business logic and the §5 invariants) → EF Core **`DbContext`** (data). **No repository / Unit-of-Work** abstraction — `DbContext` already is one; services use it directly.
- **Server-rendered Razor** for CRUD pages (Categories, Products, Regions, Tables, Payment Methods) using classic GET views + POST actions.
- **AJAX-driven order screen and dashboard.** The order screen calls **JSON endpoints** via `fetch` to add/cancel items, add/remove payments, transfer, and close — updating **Total / Paid / Remaining / stock** live, with no full page reloads. The dashboard calls JSON endpoints to feed Chart.js and the heatmap. These JSON endpoints are action methods on the same controllers (e.g. `OrdersController`, `DashboardController`) returning `JsonResult`/`IActionResult`.
- **Mapping:** Mapster between entities and ViewModels/DTOs. **Validation:** DataAnnotations on ViewModels.
- **DI lifetimes:** `DbContext` and all services registered **Scoped**.
- **Controllers stay thin:** validate input, call a service, return a View or JSON. No business rules in controllers — they live in `OrderService` / `StockService` / `StatisticsService`.

### 8.2 Folder layout
Suggested layout (single project). No Areas needed (single role).

```
CafeManagement/
├── Controllers/
│   ├── AccountController.cs          // login / logout
│   ├── DashboardController.cs        // home + statistics views + JSON endpoints (category filter)
│   ├── CategoriesController.cs
│   ├── ProductsController.cs         // CRUD + stock toggle + manual stock adjustment (details)
│   ├── RegionsController.cs
│   ├── TablesController.cs
│   ├── PaymentMethodsController.cs
│   └── OrdersController.cs           // open/close, name, add/cancel items,
│                                     //   add/remove payments, transfer to table
├── Models/
│   ├── Entities/                     // Category, Product, StockMovement, Region, Table,
│   │                                 //   PaymentMethod, Order, OrderItem, Payment,
│   │                                 //   ApplicationUser, enums
│   ├── ViewModels/
│   └── Dtos/                         // statistics DTOs (projections)
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── Migrations/
│   └── DbInitializer.cs             // seed admin user
├── Services/
│   ├── IOrderService.cs / OrderService.cs           // §5 invariants; writes stock movements on add/cancel
│   ├── IStockService.cs / StockService.cs           // initial stock + manual adjustment + movement log
│   ├── IStatisticsService.cs / StatisticsService.cs // §6 aggregations (incl. by-category, category filter)
│   └── (Category/Product/Region/Table/PaymentMethod services optional)
├── Views/
│   ├── Account/  Dashboard/  Categories/  Products/  Regions/
│   ├── Tables/   Orders/      PaymentMethods/
│   └── Shared/  (_Layout.cshtml, _ValidationScriptsPartial.cshtml)
├── wwwroot/
│   ├── css/   js/ (chart configs, heatmap render, order-screen fetch)
│   └── lib/   (SELF-HOSTED vendor files: bootstrap/, chartjs/, sweetalert2/)
├── appsettings.json   (+ appsettings.Production.json)
├── web.config         (ASP.NET Core Module for Plesk/IIS)
└── Program.cs
```

`OrderService` should expose at least: `OpenOrder(tableId, name?)`, `SetOrderName(orderId, name)`, `AddItem(orderId, productId, quantity)` (enforces stock check + writes OrderSale movement), `CancelItem(orderItemId)` (writes OrderCancelRestore movement), `AddPayment(orderId, methodId, amount)`, `RemovePayment(paymentId)`, `TransferOrder(orderId, targetTableId)` (simple move **or merge** when the target is occupied, per §5.10), `CloseOrder(orderId)`. `StockService` should expose `SetInitialStock(productId, qty)` and `AdjustStock(productId, delta, note?)`, each writing a `StockMovement`. Keep stock writes — and the whole merge reassignment — inside a single transaction/`SaveChanges` so the operation is atomic.

The **order screen's product-picker** is fed by a JSON endpoint (e.g. on `OrdersController` or a `ProductsController` action) returning selectable products **grouped by category**, with a leading virtual **"Favorites"** group built from `StatisticsService.GetTopProducts(...)` (§6.5). Soft-deleted products/categories are excluded.

---

## 9. Database & EF Core

- **Code-first**, explicit migrations (`dotnet ef migrations add`, `dotnet ef database update`).
- `decimal(18,2)` for all money fields (`Price`, `UnitPriceAtSale`, `Amount`).
- **Global query filters** for soft delete: `HasQueryFilter(e => !e.IsDeleted)` on Category, Region, Table, Product, PaymentMethod. In statistics queries that must include soft-deleted entities (e.g. a deleted product/category still in past orders), call **`IgnoreQueryFilters()`**.
- **Indexes for fast stats** (performance is a priority): `Product.CategoryId`, `Order.Status`, `Order.TableId`, `OrderItem.OrderId`, `OrderItem.ProductId`, `OrderItem.Status`, **`OrderItem.CreatedAt`**, `Payment.OrderId`, `Payment.PaymentMethodId`, `Payment.PaidAt`, `StockMovement.ProductId`, `StockMovement.CreatedAt`.
- Use **`AsNoTracking()`** for all read-only/list/statistics queries.
- Avoid N+1: project directly into DTOs (`Select(...)`) instead of loading full graphs for stats.
- Category-filtered stats join `OrderItem -> Product -> CategoryId`; ensure `Product.CategoryId` is indexed (above) so the filter stays fast.
- **Order self-reference:** configure `Order.MergedIntoOrderId` (self-FK) with `OnDelete(DeleteBehavior.NoAction/Restrict)` to avoid SQL Server cascade-cycle errors. On **merge**, reassign the source order's `OrderItem.OrderId` and `Payment.OrderId` to the target inside one transaction (§5.10).

> **Migrations on deploy:** prefer applying migrations explicitly (CLI or a deploy step) rather than auto-migrating on app startup in production.

---

## 10. UI / UX Guidelines

- **Bootstrap 5**, mobile-first responsive (the admin uses it from a phone too).
- **Category management:** simple CRUD list. At least one category must exist before products can be added.
- **Product create/edit:** required **category** dropdown; a **separate "Track stock" toggle/button** — when ON, reveal an initial **stock quantity** input; when OFF, stock is hidden entirely.
- **Product details view:** for stock-tracked products, a **stock tracking** section showing current quantity, a **manual adjust/restock** control, and the **movement history** (date, reason, change, resulting stock). Non-tracked products show no stock section.
- **Tables view:** a visual grid grouped by region; color-code free vs occupied tables. Tapping a table opens its order screen.
- **Order screen:** edit order **name**; a **product picker grouped by category** for adding items — each category is a tab/section, plus a leading **"Favorites"** group listing the best-selling products (§6.5) for fast one-tap adding; add products with quantity → running **Total**; for stock-tracked products show available stock and block/warn when insufficient (§5.12); list items with a per-item **Cancel**; add payments (amount + method) → show **Paid / Remaining**; a **Transfer** action to move the order to another table — the target may be **free** (simple move) or **occupied** (the two orders **merge**, per §5.10); a **Close** button disabled until `Remaining == 0` (per §5.5). All these actions run via **AJAX (`fetch` → JSON endpoints)** and update the screen in place, without full page reloads.
- **Dashboard:** date/hour presets + custom range + a **category filter** applied to all charts and the heatmap.
- **SweetAlert2** for delete/cancel/transfer/close/stock-adjust confirmations (optional, lightweight).
- **Currency:** Turkish Lira `₺`, two decimals, tax-free. Format consistently (e.g. `120,00 ₺`).
- Keep pages light; paginate long product/order lists.

---

## 11. Deployment — Plesk

- Target: Plesk with **.NET 9 runtime** installed (confirmed available). Publish **framework-dependent**; if runtime availability is ever in doubt, fall back to a **self-contained** publish.
- Provide a **`web.config`** with the ASP.NET Core Module handler for IIS/Plesk.
- Connection string to the Plesk-provided **MS SQL** database in `appsettings.Production.json` (do not commit secrets).
- Set `ASPNETCORE_ENVIRONMENT=Production`.
- Enforce **HTTPS** and secure auth cookies.
- Apply EF migrations as an explicit deploy step.
- All client assets are vendored under `wwwroot/lib` and published with the app — no external CDN is contacted at runtime.

---

## 12. Performance Priorities

Performance and visual statistics are the stated top priorities. Concretely:
- Server-side aggregation with **projection + `AsNoTracking()`**; never pull full entity graphs for charts.
- Use the **indexes** in §9; verify stats queries are sargable (filter on indexed `OrderItem.CreatedAt`, `Status`, `Product.CategoryId`, etc.).
- Send compact JSON to Chart.js; do shaping on the server.
- Paginate lists; lazy-load nothing heavy on the dashboard.
- (Optional, only if a dashboard query proves slow) cache aggregate results briefly — but start simple, measure first.

---

## 13. Suggested Build Order

1. Scaffold project + EF Core + Identity + seed admin + login page + global `[Authorize]`.
2. **Category** CRUD (soft delete).
3. **Product** CRUD (required category, **stock-tracking toggle**, initial stock) + **details** view with stock section; `StockService` for initial stock + manual adjustment + movement log.
4. **Region** CRUD, then **Table** CRUD (region-scoped, soft delete).
5. **PaymentMethod** CRUD (soft delete).
6. **OrderService** + Orders: open order (optional name), edit name, add items via the **category-grouped picker** (freeze price, stamp `CreatedAt`, **decrement stock + OrderSale movement** for tracked products, block if insufficient), cancel items (**restore stock + OrderCancelRestore movement**) — enforce §5 invariants.
7. Payments: add/remove with the no-overpayment invariant; **transfer/merge** between tables (§5.10); **Close** logic.
8. **StatisticsService** (incl. **`GetTopProducts`**) + Dashboard charts (Chart.js, keyed by item ordered time) + **sales-by-category** chart + filters incl. **category filter**; wire `GetTopProducts` into the picker's **"Favorites"** group.
9. **Heatmap** (CSS grid).
10. Responsive polish, currency formatting, deployment config (web.config, Production settings).

Implement and test §5 rules early and thoroughly (unit tests on OrderService recommended, especially the §5.4 no-overpayment and §5.12 stock invariants) — they are the most error-prone part of the system.
