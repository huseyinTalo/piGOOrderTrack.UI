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
| Interactivity | **Vanilla JS `fetch` (AJAX)** for the order modal, floor plan + statistics JSON endpoints |
| Statistics UI | **Card-based summary + tables** (NO Chart.js, NO heatmap — removed) |
| Floor plan | **interact.js** (minimal self-hosted implementation in `wwwroot/lib/interactjs`) — see §14 |
| Dialogs/notifications | **Bootstrap 5 only**: reusable confirm modal for destructive actions + toasts for success/info (SweetAlert2 REMOVED) |
| Hosting | Plesk (IIS / ASP.NET Core Module) |

**Explicitly NOT used:** multi-tenancy, SignalR, PWA/service workers, real-time updates, tax/VAT calculation, multi-currency. Currency is Turkish Lira (₺), tax-free, simple decimals.

**Client assets are self-hosted, not CDN.** Vendor Bootstrap (CSS + JS) and interact.js as static files under `wwwroot/lib/<name>/` and reference them with local `~/lib/...` paths. No runtime dependency on any external CDN — everything ships in the published output and works on a closed/offline network. Pin exact versions (don't track "latest").

---

## 3. Core Features

1. **Category CRUD** — name (soft delete). A product belongs to exactly one category.
2. **Product CRUD** — name, price, **category (required)**, and **optional stock tracking** (a per-product toggle). For stock-tracked products, stock follow-up (current quantity + movement history) appears in the product **details** view.
3. **Region CRUD** — a region groups tables (soft delete).
4. **Table CRUD** — each table belongs to a region (soft delete).
5. **Order management (modal + draft)** — a table holds one active order; an order may have a **name**; products are added from a **card-based, category-grouped picker with a leading "★ Favoriler" group of starred products** into a client-side **draft** that persists only on Save (§5.13); cancel items, take payments, **transfer the order to another table (merging into that table's order if it already has one)**, and close the order.
6. **Payment Method CRUD** — e.g. Cash, Credit Card (soft delete).
7. **Card-based statistics** — revenue / collected / uncollected cards, payment-method breakdown, and a product sales report table, over a calendar-day window with Bu Gün / Bu Hafta / Bu Ay quick periods (§6). No charts.
8. **Closed orders** — list + 7-day back-office correction (§5.14).
9. **Visual floor plan** — per-region responsive plan editor + live view (§14).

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

```
Payment  (1) ──────< (N) PaymentAllocation ──> (1) OrderItem   // optional item-UNIT breakdown of a payment
```

> Payments are **amount-based** (§5.3); a payment taken "by selecting item units" ADDITIONALLY carries `PaymentAllocation` rows recording how many units of which item it covered, and advances `OrderItem.PaidQuantity`. Statistics still never cross product × payment-method.

### Entities

**ApplicationUser : IdentityUser** — the single admin account.

**Category**
```
Id (int, PK)
Name (string, required)
DisplayOrder (int)                // manual sort order (drag & drop on the CRUD list, §5.16)
Color (string?, hex "#RRGGBB")    // card/tab color in the order modal (§5.17)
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
IsStarred (bool, default false)   // manual "★ Favoriler" membership (§5.11), AJAX toggle on the product list
DisplayOrder (int)                // manual sort order (drag & drop on the CRUD list, §5.16)
Color (string?, hex "#RRGGBB")    // product-card color in the order modal (falls back to Category.Color, §5.17)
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
IsSystem (bool, default false)    // seeded system method ("İndirim"); cannot be deleted (§5.15)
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
LastEditedAt (DateTime?, nullable)     // audit stamp for post-close corrections (§5.14)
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
PaidQuantity (int, default 0)     // paid units; INVARIANT: 0 <= PaidQuantity <= Quantity; remaining = Quantity - PaidQuantity
Status (enum OrderItemStatus { Active = 0, Cancelled = 1 })
CreatedAt (DateTime)              // *** the moment the product was ordered — primary stats timestamp ***
CancelledAt (DateTime?)
CancelReason (string?)            // REQUIRED (min 5 chars) when cancelling (§5.6)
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
IsDeleted (bool, default false)   // SOFT delete — deleted payments are kept for the report (§5.6)
DeletedAt (DateTime?)
DeleteReason (string?)            // REQUIRED (min 5 chars) when deleting
Order (Order)
PaymentMethod (PaymentMethod)
```
Global query filter `!IsDeleted` on Payment: deleted payments never count toward PaidAmount or any money statistic; only the deleted-payments report reads them (IgnoreQueryFilters).

**PaymentAllocation**
```
Id (int, PK)
PaymentId (int, FK -> Payment)
OrderItemId (int, FK -> OrderItem)
Quantity (int, > 0)               // units of the item covered by this payment
```
Written ONLY for "pay by selected units" payments; needed so deleting the payment can REFUND the exact units. Indexed on PaymentId and OrderItemId.

Four timestamps drive the analyses: `OrderItem.CreatedAt`, `Order.OpenedAt`, `Order.ClosedAt`, `Payment.PaidAt`. The **product-ordered time** (`OrderItem.CreatedAt`) is the basis for sales-time statistics (see §6).

---

## 5. Business Rules ⚠️ CRITICAL

These rules are the heart of correctness. Implement them in a centralized **OrderService**, not scattered across controllers.

### 5.1 One active order per table
A table has at most one order with `Status == Open` at any time. Opening an order requires the table to have no Open order. When an order is Closed, the table immediately becomes free to receive a new order.

### 5.2 Order total
`TotalAmount = SUM(LineTotal)` over **non-cancelled** items only. Cancelled items contribute 0 to the total but are retained in the database.

### 5.3 Payments are amount-based; optional item-unit allocation
Multiple payments per order are allowed (e.g. 50 ₺ Cash + 30 ₺ Card). Each payment records an amount and a method. Two modes:

- **(a) Pay by selected units:** the operator selects item units; the amount MUST equal the selection sum (`Σ units × UnitPriceAtSale`). The payment writes one `PaymentAllocation` per item and advances each `OrderItem.PaidQuantity`. Validation: selected units ≤ remaining (`Quantity − PaidQuantity`) — otherwise REJECT. **Unit selection is ENTIRELY client-side** (JS state + `sessionStorage`): selecting/deselecting units makes NO server call and writes NOTHING. `PaidQuantity`/`PaymentAllocation` are written ONLY inside the "Ödeme Al" flow (`AddPaymentAsync`, one transaction, validate-then-mutate), and the client sends allocations only when the amount equals the selection sum — any other amount is mode (b).
- **(b) Manual amount:** an amount typed without a selection behaves as before — no allocations, no `PaidQuantity` change.

**Deleting a payment REFUNDS its allocations** (each `OrderItem.PaidQuantity -= allocation.Quantity`, allocations removed, payment soft-deleted — all in ONE transaction). **An item with `PaidQuantity > 0` cannot be cancelled** (delete the covering payment first) — this is the item-unit counterpart of §5.4. On **merge** (§5.10) `PaidQuantity` travels with each item and allocations follow their Payment/OrderItem ids unchanged.

### 5.4 No-overpayment invariant ⚠️
**At all times: `PaidAmount ≤ TotalAmount`.** Overpayment is never allowed.

- **Adding a payment** of amount `X`: allowed only if `PaidAmount + X ≤ TotalAmount`. Otherwise reject.
- **Cancelling an item**: allowed only if after cancellation `PaidAmount ≤ TotalAmount − LineTotal(item)`. In other words, you cannot cancel an item if doing so would drop the order total below the amount already paid. To cancel in that situation, the user must first **delete payment(s)** to lower PaidAmount, then cancel.

### 5.5 Closing an order
An order can be closed only when **`PaidAmount == TotalAmount`** (fully covered). This includes the all-cancelled case where `TotalAmount == 0` and `PaidAmount == 0` (closed with no payment).

- **No partial closure** — closing with `RemainingAmount > 0` is rejected.
- **No auto-close** — even when fully covered, the order stays Open until the admin presses Close. The Close action must be **disabled/blocked** unless `RemainingAmount == 0`.
- Closing stamps `ClosedAt`. The closing time is independent of the items' ordered times (which drive statistics).

### 5.6 Cancellation & payment deletion (reason REQUIRED, min 5 chars)
Cancellation is at the **item level**. Cancelling sets `Status = Cancelled`, stamps `CancelledAt`, stores the **mandatory `CancelReason` (min 5 characters, validated server-side)** and removes the item's amount from the total. Cancelled items are never deleted — they feed the cancelled-items report (§6.5) but are **removed from the order modal's item/summary tables** and contribute to **no money statistic**. (If the product is stock-tracked, cancelling also restores stock — see §5.12.)

Deleting a payment asks **NO reason** (a Bootstrap confirm only) — the min-5-char rule applies to ITEM cancellation exclusively. Deletion is still a **soft delete** (`IsDeleted`, `DeletedAt`; `DeleteReason` remains an optional column): the row is kept for the deleted-payments report but never counts toward `PaidAmount`, Collected or the method breakdown, and disappears from the modal's payment list.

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

The **order screen's product picker** presents selectable products **grouped by category**, plus a leading virtual **"★ Favoriler"** group of **manually starred** products (`Product.IsStarred == true`) — see §10 and §14. Each product has an `IsStarred` flag toggled via an AJAX star button on the product list. "Favoriler" is **not** a real `Category`; a starred product keeps and also appears in its real category. Soft-deleted products are excluded. (This replaces the earlier best-seller-based Favorites.)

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

### 5.13 Draft-based order entry (no order until Save)
Order entry happens in a **Bootstrap 5 modal** on the live floor plan (§14), not on a separate page. The modal is **wide**: ~90% of the viewport on lg+ screens (custom `max-width: 90vw` on the dialog), full-width/responsive on phones. On lg+ the body splits horizontally **~65% picker (LEFT) / ~35% order items + payment (RIGHT)** via custom flex-basis columns; below the lg breakpoint the two blocks stack vertically. Product/category card sizes are fixed — the wider picker simply fits more cards per row. The modal has three parts:

1. **Product picker (LEFT column)** — products as cards, **categories as CARDS of the SAME SIZE as the product cards** (readable font, ellipsis + `title` tooltip on overflow, painted with `Category.Color` + auto-contrast text, §5.17); the **default group is "★ Favoriler"** (starred products, §5.11). Groups and cards follow `DisplayOrder` (§5.16). Tapping a card adds to the draft (with quantity).
2. **Order items (interactive, TOP-RIGHT — the ONLY item table)** — one row per item with a persistent **`selected/remaining` counter** (remaining = `Quantity − PaidQuantity`, SERVER data — survives refreshes, reopen, other devices). Each tap adds ONE unit to the selection and prefills the payment amount; one tap past the REMAINING count resets that row's selection to 0 (no decrement button). Taking a payment with a selection consumes it (3/12 → Ödeme Al → 0/9, §5.3 mode a). **A row whose remaining hits 0 is struck through; deleting the covering payment refunds the units and lifts the strike. When the order is Closed every row is struck.** The SELECTION side only lives in JS state mirrored to `sessionStorage` (`orderSelection:{orderId}`, re-applied after each render; cleared on close/correction-save); the REMAINING side always comes from the server. **Per-item cancel (§5.6, reason required) lives here; items with paid units cannot be cancelled.** Cancelled items are REMOVED from this table.
3. **Payment (BOTTOM-RIGHT)** — payment methods as **cards** (active methods only, incl. the dashed **"İndirim"** card §5.15 with its ₺/% toggle), a **"Tamamını Öde"** button that fills the amount box with the remaining total, and unit-selections in the ORDER-ITEMS table (part 2) prefill the amount. **Amount prefill is convenience only** — the §5.3 amount-based payment model is unchanged (no item↔payment link). Deleted payments disappear from the payment list (soft delete, §5.6).

**Save flow:** Kaydet asks **no confirmation**, sits at the **bottom of the modal as a full-width action button**, and reports the result with a **Bootstrap toast** ("Sipariş kaydedildi") — never a blocking dialog. Products tapped in the picker accumulate in a **client-side draft**; **nothing is written** to the database until **Kaydet (Save)**. On Save (single transaction): if the table has no Open order, create `Order(Open)` + all draft items; if it has one, append the items to it. Stock decrement + `OrderSale` movements happen server-side at Save time, and all §5 invariants are re-validated there. Closing the modal without saving writes nothing. Once an order exists, payments (add/remove), item cancel, name edit and Close run in the same modal via the existing AJAX endpoints and **persist immediately** (they are not drafted).

### 5.14 Editing closed orders (7-day back-office correction window)
A **closed-orders list** page shows Closed orders (close time `dd/MM/yyyy HH:mm`, table, total, payment methods used); clicking a row opens the correction modal. **The correction modal is the SAME component as the order modal (§5.13)** — same picker/summary/payment layout — but in closed-edit mode: item **add** and **cancel** plus payment add/remove/**method change** are all drafted client-side. Only orders whose `ClosedAt` is within the **last 7 days** are editable; older orders open **read-only**.

- Edits are drafted client-side and applied in **one transaction** on Save.
- A correction **does not re-occupy the table** and never creates a second Open order — the order **stays `Closed`**.
- On Save, §5.4 (no overpayment) is re-validated and **`PaidAmount == TotalAmount` must hold** at the end (the order remains a validly closed order).
- Cancelling a stock-tracked item restores stock + writes an `OrderCancelRestore` movement, as usual.
- `Order.LastEditedAt` (nullable) is stamped as an audit marker.

### 5.15 Discount ("İndirim" — treated like a payment method)
A seeded, **system** payment method named **"İndirim"** (`PaymentMethod.IsSystem == true`, cannot be deleted). A discount is applied from the payment section and stored as a normal `Payment` row with that method:

- Two application paths: over the **whole bill** or over **selected order items**; in both, the operator may enter an **amount (₺)** or a **percentage** (% of the selection sum, or of the remaining total when nothing is selected — converted to an amount client-side).
- A discount **does NOT reduce `TotalAmount`**; it **adds to `PaidAmount`** and is subject to §5.4 (no overpayment). Example: 300 ₺ order → 250 ₺ Cash + 50 ₺ İndirim → Paid == Total == 300 → order can close.
- **No reason/explanation is asked** when applying a discount.
- Statistics (§6.3): discounts are **excluded from Collected**; they appear as their **own card** and as their own row in the method breakdown.

### 5.16 Manual display order (per-category DisplayOrder + drag-to-sort)
`Category.DisplayOrder` orders the categories; `Product.DisplayOrder` orders products **WITHIN their own category** (it is NOT a global sequence — every category restarts at 1). Everywhere products are listed the sort is the same, so the CRUD list mirrors the order modal's picker exactly:
.OrderBy(p => p.Category.DisplayOrder).ThenBy(p => p.CategoryId)
.ThenBy(p => p.DisplayOrder).ThenBy(p => p.Id)
On the Category and Product CRUD lists rows are reordered by **dragging** (hand-written vanilla JS with Pointer Events — works with mouse AND touch; NO extra library). The new order is batch-saved with a **"Sırayı Kaydet"** button.

- **Product drag requires an ACTIVE category filter** (§5.18) — reordering is category-scoped, and only a single-category view makes the target ordering unambiguous. With "Tüm kategoriler" selected, dragging is blocked with a warning toast ("Sürükleyerek sıralama için önce bir kategori seçin."). Dragging is additionally only enabled while the list is sorted by the "Sıra" column. (Categories drag with no such filter condition — their order IS global.)
- **Sıra column display:** with no category filter the numbers would be meaningless side by side (many rows showing 1), so the column renders `—`; selecting a category restores the real 1..N values.
- **Save payload:** `POST /Products/Reorder` with `{ categoryId, orderedIds[] }` → the service verifies **every posted id belongs to `categoryId`** (rejects stale/foreign ids with a 400) and writes `DisplayOrder = index + 1` for that category only, in one transaction. Changing the filter while an unsaved reorder is pending is blocked with a warning toast.
- **New products** get `max(DisplayOrder) + 1` **within their category**.
- **Category change on edit** re-seats the product at the end of its NEW category (`max + 1` there) — carrying the old number over would collide with an existing row.
- A migration renumbered existing rows per category: `ROW_NUMBER() OVER (PARTITION BY CategoryId ORDER BY DisplayOrder, Name)`.

### 5.17 Colors (category + product)
`Category.Color` and `Product.Color` are optional hex colors (`#RRGGBB`) picked with the native `<input type="color">` on the CRUD forms. In the order modal the **category cards and product cards are painted with these colors** (a product without its own color inherits its category's). Text color is auto-contrasted from the background (light background → dark text, dark background → light text; `contrastText()` in `site.js`). CRUD lists show a color dot per row.

### 5.18 CRUD list sorting + filtering
Category and Product lists support **client-side column sorting** (Sıra / Ad / Ürün Sayısı on categories; Sıra / Ad / Fiyat on products, asc ↔ desc toggle) and the Product list has a **category filter** dropdown (all / one category). Drag-to-sort is disabled outside the DisplayOrder sort (§5.16). Sort and filter state is mirrored to the URL query string (?cat=<categoryId>&sort=<key>&dir=<asc|desc>) via history.replaceState, re-applied on load, and carried through Create/Edit/Delete redirects (returnUrl) so a list operation never resets the view. The filtered list URL is shareable.

### Worked example
> 300 ₺ order, 300 ₺ paid (not yet closed). Admin wants to cancel a 50 ₺ item → would make TotalAmount 250 ₺ < PaidAmount 300 ₺ → **blocked** (Rule 5.4). Admin must first delete ≥ 50 ₺ of payments, then cancel. Alternatively: cancel items down to 0 ₺ with no payment → order closes with 0 revenue and the cancelled items recorded. If a cancelled item's product is stock-tracked, its stock is restored on cancel.

---

## 6. Statistics (card-based — NO charts)

**There are no charts and no heatmap.** Chart.js is not used and is not vendored. All statistics are **cards and tables**, computed **server-side** (LINQ/EF projections into DTOs) and delivered as compact JSON to vanilla-JS views.

### 6.1 Time basis
- Sales figures (revenue, product sales report) are keyed by **`OrderItem.CreatedAt`** over **Active** items only — the moment each product was ordered, not the close time.
- Payment figures (collected amounts, per-method breakdown) are keyed by **`Payment.PaidAt`**.

### 6.2 Business day == CALENDAR day
**The former 06:00→03:00 window is REMOVED.** A business day is the plain **calendar day (00:00 → next day 00:00, local time)**: sales after midnight belong to the **new** day. The helper `BusinessDay.CurrentWindow` returns `[date, date+1)` entirely in local time — no UTC conversion anywhere (see the time policy in §9). All times display 24-hour (`HH:mm`, no AM/PM).

### 6.3 Cards
- **Ciro (Revenue)** = sum of Active items' `LineTotal` in the window (cancelled items never count — §5.2).
- **Alınan ödeme (Collected)** = sum of **non-deleted, non-discount** `Payment.Amount` in the window (soft-deleted payments and "İndirim" are excluded).
- **İndirim (Discount)** = sum of "İndirim" payments in the window — its **own card**, never inside Collected.
- **Alınmamış ödeme (Uncollected)** = Ciro − Alınan − İndirim (i.e. the remaining amount of open orders).
- **Payment-method breakdown** = amount per `PaymentMethod`, each as its own card/row; the "İndirim" row is flagged and NOT part of the Collected total.

### 6.4 Filter + quick-period buttons
An optional **date + time range** (from/to) can replace the default window; the same cards are recomputed for that range. The picker's **end hour is INCLUSIVE** (23 means "through 23:59"; the server widens the half-open query window by one hour).

Three quick buttons set the **FULL period** (never "so far"):
- **Bu Gün** — today's full calendar day (00:00–23:59).
- **Bu Hafta** — Monday → Sunday of the current week, all 7 days.
- **Bu Ay** — the 1st → the LAST day of the current month (28/29/30/31).

### 6.5 Product sales report (paid sales + separate cancel/delete tables)
A separate statistic for a selected date range (same window semantics as §6.4); `dd/MM/yyyy HH:mm` format.

- **MAIN table — paid sales only:** Active items of **CLOSED orders only** (a closed order's products are by definition fully paid, §5.5) — columns: **product, category, quantity sold, revenue**; based on `OrderItem.CreatedAt`.
  - **Category filter:** all categories or one selected category (server-side `categoryId` filter on `Product.CategoryId`).
  - **Sorting:** the quantity and revenue columns are sortable, descending ↔ ascending (client-side toggle).
- **SEPARATE table 1 — cancelled items:** product, quantity, amount, **cancel reason (`CancelReason`)**, date (`CancelledAt`). Included in NO money statistic.
- **SEPARATE table 2 — deleted payments:** amount, payment method, date (`DeletedAt`) — **no reason column** (payment deletion asks none). Included in NO money statistic.

### 6.6 Date/time display format (app-wide)
**One format everywhere** — display AND all date-picker inputs: **`dd/MM/yyyy HH:mm`** (no seconds). Use the shared helpers (`DateDisplay` in C#, `formatDate`/`formatTime`/`formatDateTime` in `site.js`). Display-only — stored `DateTime` values are untouched. **Single exception:** the table occupancy timer (§14.3) shows an elapsed duration as `HH:mm`.

### 6.7 Hour-only time pickers + default-filled inputs
All TIME pickers (statistics/report ranges) select **whole hours only — no minutes, 24-hour, no AM/PM** (a date input + an hour `<select>` 00–23). Display of timestamps stays `dd/MM/yyyy HH:mm`.

On every statistics/report screen AND the closed-orders list, the from/to inputs are **pre-filled client-side at page load** (never empty) with the **FULL current month**: 1st 00:00 → last day 23:00 (inclusive end hour) — even mid-month, NOT "month so far" (`monthRange()` in `site.js`).

### 6.8 Culture pinned to tr-TR
The request culture is **fixed app-wide to `tr-TR`** via `RequestLocalization` in `Program.cs` with the request-culture providers CLEARED — it never varies by browser/Accept-Language. Dates `dd/MM/yyyy HH:mm`, money `₺` with two decimals and the Turkish decimal separator (e.g. `1.234,56 ₺`).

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
- **AJAX-driven order modal, floor plan and statistics.** The order modal calls **JSON endpoints** via `fetch` to save the draft, cancel items, add/remove payments, transfer, and close — updating **Total / Paid / Remaining / stock** live, with no full page reloads. The statistics page calls JSON endpoints for the summary cards and product sales report. These JSON endpoints are action methods on the same controllers (e.g. `OrdersController`, `DashboardController`, `FloorPlanController`) returning `JsonResult`/`IActionResult`.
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
│   └── lib/   (SELF-HOSTED vendor files: bootstrap/, interactjs/, sweetalert2/)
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

### Time policy (LOCAL time via IClock)
Single server, single branch → **all timestamps are stored in LOCAL time (Europe/Istanbul)**. The single source of time is the **`IClock`** service (`SystemClock`, registered as Singleton). **Never call `DateTime.UtcNow` / `DateTime.Now` / `DateTime.Today` directly** — inject `IClock` (services, controllers, seeding included). No UTC ValueConverters on DateTime columns, no UTC JSON converter; filter inputs, `BusinessDay` windows and stored values all share the same local base. (A one-time migration `ShiftUtcTimestampsToLocal` shifted pre-policy UTC rows +3h; it is inherently idempotent via `__EFMigrationsHistory`.)

### Id policy (IDENTITY only — no manual assignment)
Primary keys are **always database-generated** (SQL Server IDENTITY; every entity config declares `ValueGeneratedOnAdd()` explicitly). **Id is NEVER set manually and NEVER mapped** from a DTO/ViewModel onto an entity — `MapsterConfig.Register()` explicitly `Ignore(dest => dest.Id)` on every DTO→Entity direction (Entity→DTO may map Id freely). Inserts leave Id unset; use `entity.Id` only AFTER `SaveChanges`. Updates always load the tracked entity first (`FirstOrDefault`/`FindAsync`) and mutate it — never `Attach`/`Update` a detached object with a hand-set Id. `Data/Scripts/fix-identity.sql` detects Id=0 rows and reseeds drifted IDENTITY counters (`DBCC CHECKIDENT`).

---

## 10. UI / UX Guidelines

- **Bootstrap 5**, mobile-first responsive (the admin uses it from a phone too).
- **Category management:** CRUD list with **drag-to-sort + "Sırayı Kaydet"** (§5.16), column sorting (§5.18) and a **color picker** on the form (§5.17). At least one category must exist before products can be added.
- **Product create/edit:** required **category** dropdown; a **color picker** (§5.17); a **separate "Track stock" toggle/button** — when ON, reveal an initial **stock quantity** input; when OFF, stock is hidden entirely.
- **Product details view:** for stock-tracked products, a **stock tracking** section showing current quantity, a **manual adjust/restock** control, and the **movement history** (date, reason, change, resulting stock). Non-tracked products show no stock section.
- **Tables view = live floor plan (§14):** the default landing page; **regions as tabs**, color-coded free vs occupied tables with seat dots and a live **occupancy timer (HH:mm)** on occupied tables. **If the open order has a `Name`, it is shown on the table INSTEAD of the table name** (reverts to the table name when the order closes). Tapping a table opens the **order modal** (no separate page).
- **Order modal (Bootstrap 5, shared component §5.13/§5.14):** layout — **picker LEFT, order items TOP-RIGHT, payment BOTTOM-RIGHT**; product picker as **cards with SAME-SIZE category cards** (colored per §5.17, ordered per §5.16), **"★ Favoriler" default group** (§5.11); tapping a card adds to a **client-side draft** — **nothing persists until Kaydet**. A single **Order items** table (aligned columns product/qty/unit price/line total; **tap = +1 unit** into the payment amount, one tap past the quantity resets that row to 0; selection kept in JS state + sessionStorage so it survives re-renders and re-opens; per-item cancel §5.6 with mandatory reason) — the read-only grouped summary was REMOVED. **Cancelled items and deleted payments disappear from these tables.** **Payment methods as cards** (incl. dashed **"İndirim"** with ₺/% toggle, §5.15) + **"Tamamını Öde"**. Strike-through per the PaidQuantity rule (§5.3/§5.13): remaining 0 = struck, payment deletion refunds and un-strikes, closed order = all struck. For stock-tracked products show available stock and block when insufficient (§5.12). Once the order exists: name edit, per-item cancel, add/delete payments → **Total / Paid / Remaining**, and a **Close** button disabled until `Remaining == 0` (§5.5) — these persist immediately via **AJAX**, no full page reloads. (Transfer/merge per §5.10 remains available via the order endpoints.) The same component drives closed-order corrections (§5.14).
- **Product list:** an AJAX **star toggle** per row to mark/unmark Favorites (§5.11); **drag-to-sort + "Sırayı Kaydet"**, column sorting and a **category filter** (§5.16/§5.18); color dot per row.
- **Closed orders page:** list; clicking a row opens the shared order modal in 7-day correction mode per §5.14.
- **Statistics page:** card-based summary + product sales report with **category filter + sortable columns** per §6 (no charts).
- **Date/time:** one format everywhere, `dd/MM/yyyy HH:mm` (§6.6); date inputs default-filled on load (§6.7).
- **Dialog policy (Bootstrap 5 only):** destructive actions (item cancel, payment delete, table/region/product delete, close order) confirm via the reusable **Bootstrap confirm modal** (`_Layout`'s `#appConfirmModal`, `confirmDialog()` — supports an optional reason input); success/info feedback via **Bootstrap toasts** (`showToast()`). SweetAlert2 is NOT used.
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

Performance and clear statistics are the stated top priorities. Concretely:
- Server-side aggregation with **projection + `AsNoTracking()`**; never pull full entity graphs for stats.
- Use the **indexes** in §9; verify stats queries are sargable (filter on indexed `OrderItem.CreatedAt`, `Status`, `Product.CategoryId`, etc.).
- Send compact JSON to the card/table views; do shaping on the server.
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
8. **StatisticsService** + card-based statistics page (§6): summary cards, payment-method breakdown, product sales report, business-day window + custom date/time filter. Wire `IsStarred` into the picker's **"★ Favoriler"** group.
9. **Floor plan** (§14) + order modal with draft (§5.13) + closed-order list & correction (§5.14).
10. Responsive polish, currency formatting, deployment config (web.config, Production settings).

Implement and test §5 rules early and thoroughly (unit tests on OrderService recommended, especially the §5.4 no-overpayment and §5.12 stock invariants) — they are the most error-prone part of the system.

---

## 14. Visual Floor Plan

DOM-based (no canvas): each table is an absolutely positioned `<div>` inside its region's container. Drag/resize via a minimal **self-hosted interact.js** implementation (`wwwroot/lib/interactjs/interact.min.js`, Pointer Events, mouse + touch).

### 14.1 Data model
- `Region.GridWidth` / `GridHeight` (defaults 600×400) — each region renders its **own grid container**.
- `Table.PosX/PosY` — **logical coordinates relative to the owning region's container** (not a shared plan); `Width/Height/Rotation`, `Shape` (`Rectangle=0, Circle=1`), `Seats` (nullable).

### 14.2 Single editor page (`FloorPlan/Index`) — regions as TABS
Region add/rename/resize/delete **and** table add/edit/delete **and** drag/resize layout all live on **one page**; every operation goes through the AJAX→JSON pattern (`FloorPlanController` → `FloorPlanService`). There are no separate Region/Table CRUD pages or controllers. Inter-region moves via the region dropdown in the table edit panel. Layout changes batch-save via `SaveLayout` (server clamps positions/sizes to the region's grid bounds).

**Regions render as Bootstrap 5 nav-tabs on EVERY page that shows the plan (editor AND live view)** — not stacked panels. One region grid is visible at a time; adding a region adds a tab (and activates it). Each region grid stays responsive per §14.7.

### 14.3 Live view (`FloorPlan/Live`) — default landing page
Region tabs (§14.2); free/occupied color coding; tapping a table opens the **order modal** (§5.13). Occupancy refreshes after save/close.

**Occupancy timer:** every occupied table shows a live client-side counter of the time elapsed since `Order.OpenedAt`, displayed as a duration in **HH:mm** (the one exception to §6.6's date format — it's a duration, not a timestamp). The server sends `OpenedAt` (UTC) in the floor-plan data; JS computes and ticks the elapsed time.

**Order name on the table:** when the open order has a `Name`, the live view renders it **instead of the table name**; when the order is closed the table name returns (the plan data carries `OpenOrderName` only for open orders).

### 14.4 Table labels + minimum size
Label font is computed from the table's **logical** box (valid under CSS scaling): `fontSize = clamp(11px, min(width, height) × 0.20, 24px)`; names longer than ~12 chars drop one step; overflow gets **ellipsis** with the full name in `title`. The live label is **two lines**: bold name (order name replaces table name while open) on top, small occupancy timer below. **Minimum table size 130×90** (enforced in the editor via interact.js `restrictSize`, in JS clamps AND server-side); **default new table 160×110**. Existing tables' stored sizes are never altered — defaults/minimums apply to NEW tables and new edits only.

### 14.5 Seat visualization
`Seats` renders as small **dots on the table shape's perimeter** in BOTH editor and live view — rectangles distribute dots along the four edges (perimeter walk), circles place them around the circumference (trigonometry). The order modal header shows a seat-count badge.

### 14.6 Grid — fixed 1px (no selector)
The grid step is a **fixed 1px** for both the visual grid and snapping (there is no grid-size selector). Snapping to 1px = rounding to integers in logical coordinates; a 1px visual grid has no visible pattern, so containers use a plain background. Snap origin is the container's top-left (0,0).

### 14.7 Responsive scaling + drift-free drag (edit AND live)
Both the editor and the live view scale **each region's grid to its card width, preserving aspect ratio**, via a `transform: scale()` wrapper (`transform-origin: top left`). Positions always stay in **logical units**; only rendering is scaled.

Because the editor is scaled, interact.js pointer deltas must be converted from screen to logical space. The drift-free drag model:
1. On every `dragmove`: `logical = el.offsetLeft/offsetTop + event.dx/dy ÷ currentScale` (`offsetLeft/Top` are unaffected by `transform`, so they ARE the logical position).
2. Snap to the 1px grid and **round to an integer**.
3. Assign directly to `style.left/top` (single positioning model — never mix in `transform: translate` for positioning, never accumulate deltas in `dataset`).

Resize uses the same scale-compensated incremental deltas. This supersedes the earlier "no scale in edit mode" rule: edit mode is scaled AND drift-free.

### 14.8 Snap-to-object (align tables to each other while dragging)
The 1px grid alone cannot produce pixel-perfect rows/columns of tables (every position is valid), so the editor also aligns the dragged table to the **other tables of the SAME region** (soft-deleted tables and the dragged table itself excluded):

- **X axis** (for vertical stacking): dragged left↔candidate left, right↔right, left↔right and right↔left (adjacent placement), and center-X↔center-X.
- **Y axis** (for side-by-side rows): top↔top, bottom↔bottom, top↔bottom, bottom↔top, and center-Y↔center-Y. Center lines pair only with center lines, edges only with edges.
- **Threshold: 5px** in LOGICAL coordinates; among multiple candidates within the threshold the **closest** wins. X and Y are evaluated **independently** — one drag can align to one table on X and another on Y.
- Object alignment runs FIRST; with no candidate in range the plain 1px grid snap applies. Region-bounds clamping and the single left/top positioning model (§14.7) are unchanged.
- **Visual hint:** an active alignment draws a thin guide line in the region container (vertical line for an X match, horizontal for a Y match), removed when the drag/resize ends.
- **Resize** applies the same alignment to the moving right/bottom edge (edge↔edge only, min-size 130×90 respected).
