/*
 * Shared order modal (Views/Shared/_OrderModal.cshtml).
 * Two modes with the SAME component:
 *   - 'live':   open/append orders on the live floor plan. Draft items persist only on Kaydet;
 *               payments / item cancel / close persist immediately (AJAX).
 *   - 'closed': 7-day back-office correction of a Closed order — everything drafted, applied
 *               atomically on Kaydet; the order stays Closed, Paid == Total re-validated.
 *
 * Item cancellation REQUIRES a reason (min 5 chars); payment deletion asks none.
 * ITEM-UNIT PAYMENT TRACKING: each row shows a persistent `selected/remaining`
 * counter (remaining = Quantity - PaidQuantity, SERVER-side data). Taking a payment
 * with selected units writes PaymentAllocations and advances PaidQuantity; deleting
 * that payment refunds the units. A row with remaining == 0 is struck through
 * (and every row is struck when the order is Closed).
 * Discount ("İndirim", IsSystem method): added like a payment (₺ or % input), counts toward
 * PaidAmount (§5.4 applies) but is reported separately in statistics; no reason required.
 */
const OrderModal = (function () {
    let bsModal = null;
    let mode = 'live';          // 'live' | 'closed'
    let readOnly = false;
    let table = null;           // live mode
    let order = null;           // persisted order dto (null while only drafting a new order)
    let onChanged = null;

    // Drafts
    let draft = [];             // additions: [{productId, name, price, quantity}]
    let draftCancels = [];      // closed mode: [{orderItemId, reason}]
    let removePayments = [];    // closed mode: [{paymentId, reason}]
    let changeMethods = {};     // closed mode: paymentId -> new methodId
    let addPayments = [];       // closed mode: [{methodId, amount, methodName}]

    let pickerGroups = null;
    let paymentMethods = null;
    let selectedMethodId = null;
    let discountMode = 'amount';    // 'amount' | 'percent' (only for the İndirim method)

    // Unit-level selection in the ORDER ITEMS table (amount-fill convenience only).
    // Keys: "p<itemId>" persisted, "d<index>" draft. Value: selected unit count.
    let selUnits = new Map();

    function esc(s) {
        return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function el(id) { return document.getElementById(id); }

    function resetState() {
        order = null;
        draft = [];
        draftCancels = [];
        removePayments = [];
        changeMethods = {};
        addPayments = [];
        selUnits = new Map();
        discountMode = 'amount';
    }

    // ─── Selection persistence ────────────────────────────────────────────
    // The unit-selection lives in the JS STATE (selUnits map), never in the DOM;
    // every render re-applies badges from it, so re-renders (e.g. after adding a
    // payment) can no longer wipe the selection. It is also mirrored to
    // sessionStorage (keyed by order id) so closing and reopening the modal
    // restores it; the key is cleared when the order is closed / the correction
    // is saved. Only persisted item keys (p*) are stored — draft rows die with
    // the draft anyway.
    function selectionStorageKey() {
        if (order) return `orderSelection:${order.id}`;
        return null;
    }

    function saveSelection() {
        const key = selectionStorageKey();
        if (!key) return;
        const data = {};
        selUnits.forEach((count, k) => { if (k.startsWith('p')) data[k] = count; });
        try { sessionStorage.setItem(key, JSON.stringify(data)); } catch { }
    }

    function loadSelection() {
        const key = selectionStorageKey();
        if (!key) return;
        try {
            const raw = sessionStorage.getItem(key);
            if (!raw) return;
            const data = JSON.parse(raw);
            Object.entries(data).forEach(([k, count]) => selUnits.set(k, count));
        } catch { }
    }

    function clearSelectionStorage() {
        const key = selectionStorageKey();
        if (key) { try { sessionStorage.removeItem(key); } catch { } }
    }

    async function ensureLookups() {
        if (!pickerGroups) pickerGroups = await getJson('/Orders/ProductPicker') || [];
        if (!paymentMethods) {
            paymentMethods = await getJson('/Orders/PaymentMethods') || [];
            const firstNormal = paymentMethods.find(m => !m.isSystem);
            selectedMethodId = firstNormal ? firstNormal.id : (paymentMethods[0]?.id ?? null);
        }
    }

    // ─── Public entry points ─────────────────────────────────────────────────

    async function openForTable(t) {
        mode = 'live';
        readOnly = false;
        table = t;
        resetState();
        await ensureLookups();

        el('omTitle').textContent = `Masa: ${t.name}`;
        const seats = el('omSeats');
        if (t.seats) { seats.textContent = `${t.seats} koltuk`; seats.style.display = ''; }
        else seats.style.display = 'none';
        el('omClosedBadge').style.display = 'none';
        el('omReadOnlyBadge').style.display = 'none';
        el('omOrderName').value = '';

        const existing = await getJson(`/Orders/GetActiveOrder?tableId=${t.id}`);
        order = existing && existing.id ? existing : null;
        loadSelection();

        renderAll();
        show();
    }

    async function openForClosed(orderId, editable) {
        mode = 'closed';
        readOnly = !editable;
        table = null;
        resetState();
        await ensureLookups();

        order = await getJson(`/Orders/GetOrder?orderId=${orderId}`);
        if (!order) { showToast('Sipariş yüklenemedi.', 'error'); return; }

        el('omTitle').textContent = `Masa: ${order.tableName}`;
        el('omSeats').style.display = 'none';
        el('omClosedBadge').style.display = '';
        el('omReadOnlyBadge').style.display = readOnly ? '' : 'none';
        el('omOrderName').value = order.name || '';
        loadSelection();

        renderAll();
        show();
    }

    function show() {
        bsModal = bsModal || new bootstrap.Modal(el('orderModal'));
        bsModal.show();
    }

    // ─── Picker: category tabs, "★ Favoriler" default ────────────────────────

    let activeGroupKey = null;

    function isFavGroup(name) { return name.includes('Favoriler'); }

    function renderPicker() {
        const tabs = el('omCatTabs');
        const panes = el('omCatPanes');
        el('omPickerSection').style.display = readOnly ? 'none' : '';
        tabs.innerHTML = '';
        panes.innerHTML = '';
        if (readOnly) return;

        const groups = pickerGroups || [];
        if (!groups.length) return;

        if (!groups.find(g => g.groupName === activeGroupKey)) {
            const fav = groups.find(g => isFavGroup(g.groupName));
            activeGroupKey = fav ? fav.groupName : groups[0].groupName;
        }

        const cardsWrap = document.createElement('div');
        cardsWrap.className = 'd-flex flex-wrap gap-2';
        panes.appendChild(cardsWrap);

        groups.forEach(g => {
            // Category CARD (same size as product cards), painted with the category color.
            const cat = document.createElement('div');
            cat.className = 'cat-card';
            cat.dataset.group = g.groupName;
            cat.innerHTML = '<div class="c-name"></div>';
            const nameEl = cat.querySelector('.c-name');
            nameEl.textContent = g.groupName;
            nameEl.title = g.groupName;   // full name on hover when ellipsed
            paintCard(cat, g.color);
            cat.addEventListener('click', () => {
                activeGroupKey = g.groupName;
                applyPickerFilter();
            });
            tabs.appendChild(cat);

            g.products.forEach(p => {
                const card = document.createElement('div');
                card.className = 'product-card';
                card.dataset.group = g.groupName;
                card.dataset.starred = isFavGroup(g.groupName) ? 'true' : 'false';
                card.innerHTML = `<div class="p-name"></div><div class="p-price"></div>` +
                    (p.trackStock ? `<div class="p-stock">Stok: ${p.stockQuantity}</div>` : '');
                const pName = card.querySelector('.p-name');
                pName.textContent = p.name;
                pName.title = p.name;
                card.querySelector('.p-price').textContent = formatMoney(p.price);
                paintCard(card, p.color);
                card.addEventListener('click', () => addToDraft(p));
                cardsWrap.appendChild(card);
            });
        });

        applyPickerFilter();
    }

    function applyPickerFilter() {
        el('omCatTabs').querySelectorAll('.cat-card').forEach(a => {
            a.classList.toggle('active', a.dataset.group === activeGroupKey);
        });
        el('omCatPanes').querySelectorAll('.product-card').forEach(card => {
            card.style.display = card.dataset.group === activeGroupKey ? '' : 'none';
        });
    }

    function addToDraft(p) {
        const existing = draft.find(d => d.productId === p.id);
        if (existing) existing.quantity++;
        else draft.push({ productId: p.id, name: p.name, price: p.price, quantity: 1 });
        refreshTables();
    }

    // ─── A) ORDER ITEMS (interactive, ungrouped) ─────────────────────────────
    // Cancelled items are REMOVED from this table entirely (they only appear in
    // the product-sales report's cancelled-items table).

    function itemRows() {
        const rows = [];
        (order ? order.items : []).forEach(i => {
            if (i.status === 1) return;   // cancelled → not shown anywhere in the modal
            const dc = mode === 'closed' ? draftCancels.find(c => c.orderItemId === i.id) : null;
            rows.push({
                key: `p${i.id}`,
                itemId: i.id,
                name: i.productName,
                quantity: i.quantity,
                paidQuantity: i.paidQuantity || 0,
                remaining: Math.max(0, i.quantity - (i.paidQuantity || 0)),
                unitPrice: i.unitPriceAtSale,
                amount: i.lineTotal,
                draftCancelled: !!dc,
                isDraft: false
            });
        });
        draft.forEach((d, idx) => {
            rows.push({
                key: `d${idx}`,
                draftIndex: idx,
                name: d.name,
                quantity: d.quantity,
                paidQuantity: 0,
                remaining: d.quantity,
                unitPrice: d.price,
                amount: d.price * d.quantity,
                draftCancelled: false,
                isDraft: true
            });
        });
        return rows;
    }

    // Strike-through rule: a row whose REMAINING units hit 0 (fully paid) is
    // struck; when the order is Closed every row is struck. Deleting a payment
    // refunds units server-side, remaining rises above 0 and the strike lifts.
    // FIXED: Strikethrough is forced on ALL rows in closed mode or when order is already closed
    function isRowStruck(r) {
        if (mode === 'closed') return true;
        if (order && order.status === 1) return true;
        return !r.isDraft && r.remaining === 0;
    }

    function renderItems() {
        const body = el('omItemsBody');
        body.innerHTML = '';
        const rows = itemRows();

        if (!rows.length) {
            body.innerHTML = '<tr><td colspan="5" class="text-muted small text-center">Henüz ürün yok.</td></tr>';
            return;
        }

        rows.forEach(r => {
            const selCount = Math.min(selUnits.get(r.key) || 0, r.remaining);
            const tr = document.createElement('tr');
            tr.className = 'item-row' +
                (selCount > 0 ? ' selected' : '') +
                (isRowStruck(r) && !r.draftCancelled ? ' paid-struck' : '') +
                (r.draftCancelled ? ' paid-struck' : '');

            // Persistent counter: selected/REMAINING (remaining comes from the server —
            // PaidQuantity — so it survives refreshes and other devices).
            const badges =
                (r.isDraft ? ' <span class="badge bg-info badge-draft">taslak</span>' : '') +
                (r.draftCancelled ? ' <span class="badge bg-warning text-dark badge-draft">iptal (taslak)</span>' : '') +
                ` <span class="badge ${selCount > 0 ? 'bg-primary' : 'bg-secondary'} sel-badge">${selCount}/${r.remaining}</span>`;

            tr.innerHTML = `
                <td>${esc(r.name)}${badges}</td>
                <td class="text-end">${r.quantity}</td>
                <td class="text-end">${formatMoney(r.unitPrice)}</td>
                <td class="text-end">${formatMoney(r.amount)}</td>
                <td class="text-end"></td>`;

            const actions = tr.children[4];
            if (!readOnly && !r.draftCancelled) {
                if (r.isDraft) {
                    const minus = document.createElement('button');
                    minus.className = 'btn btn-sm btn-outline-danger py-0';
                    minus.textContent = '−';
                    minus.title = 'Taslaktan bir adet çıkar';
                    minus.addEventListener('click', e => {
                        e.stopPropagation();
                        const d = draft[r.draftIndex];
                        if (d && --d.quantity <= 0) draft.splice(r.draftIndex, 1);
                        selUnits.delete(r.key);
                        refreshTables();
                    });
                    actions.appendChild(minus);
                } else {
                    const cancelBtn = document.createElement('button');
                    cancelBtn.className = 'btn btn-sm btn-outline-danger py-0';
                    cancelBtn.textContent = 'İptal';
                    cancelBtn.addEventListener('click', async e => {
                        e.stopPropagation();
                        const reason = await confirmDialog(`${r.name} kalemi iptal edilecek.`, 'Kalem İptali',
                            { input: true, minLength: 5, placeholder: 'İptal açıklaması (zorunlu, en az 5 karakter)' });
                        if (reason === null) return;
                        if (mode === 'live') {
                            try {
                                order = await postJson('/Orders/CancelItem', { orderItemId: r.itemId, reason });
                                selUnits.delete(r.key);
                                saveSelection();
                                renderAll();
                                showToast('Kalem iptal edildi.');
                                if (onChanged) onChanged();
                            } catch (err) { showToast(err.message, 'error'); }
                        } else {
                            draftCancels.push({ orderItemId: r.itemId, reason });
                            selUnits.delete(r.key);
                            saveSelection();
                            refreshTables();
                        }
                    });
                    actions.appendChild(cancelBtn);
                }
            }
            if (!readOnly && r.draftCancelled) {
                const undo = document.createElement('button');
                undo.className = 'btn btn-sm btn-outline-secondary py-0';
                undo.textContent = 'geri al';
                undo.addEventListener('click', e => {
                    e.stopPropagation();
                    draftCancels = draftCancels.filter(c => c.orderItemId !== r.itemId);
                    refreshTables();
                });
                actions.appendChild(undo);
            }

            // Unit-by-unit amount fill: each click adds ONE unit; one click past
            // the row's REMAINING count resets the row's selection to 0.
            if (!r.draftCancelled && r.remaining > 0) {
                tr.addEventListener('click', () => {
                    const cur = selUnits.get(r.key) || 0;
                    const next = cur + 1;
                    if (next > r.remaining) selUnits.delete(r.key);
                    else selUnits.set(r.key, next);
                    saveSelection();
                    renderItems();
                    fillAmountFromSelection();
                });
            }

            body.appendChild(tr);
        });
    }

    function selectionSum() {
        let sum = 0;
        itemRows().forEach(r => {
            const c = selUnits.get(r.key) || 0;
            if (c > 0 && !r.draftCancelled) sum += Math.min(c, r.remaining) * r.unitPrice;
        });
        return sum;
    }

    // Allocations for a payment: selected units of PERSISTED items (capped at remaining).
    function selectedAllocations() {
        const allocs = [];
        itemRows().forEach(r => {
            const c = Math.min(selUnits.get(r.key) || 0, r.remaining);
            if (c > 0 && !r.isDraft && !r.draftCancelled) {
                allocs.push({ orderItemId: r.itemId, quantity: c });
            }
        });
        return allocs;
    }

    function fillAmountFromSelection() {
        const sum = selectionSum();
        if (sum > 0) el('omPaymentAmount').value = sum.toFixed(2);
    }

    // ─── Payments ────────────────────────────────────────────────────────────

    function selectedMethod() {
        return (paymentMethods || []).find(m => m.id === selectedMethodId) || null;
    }

    function renderMethodCards() {
        const wrap = el('omMethodCards');
        wrap.innerHTML = '';
        (paymentMethods || []).forEach(m => {
            const card = document.createElement('div');
            card.className = 'pay-method-card' + (m.id === selectedMethodId ? ' selected' : '') + (m.isSystem ? ' discount' : '');
            card.textContent = m.name;
            card.addEventListener('click', () => {
                selectedMethodId = m.id;
                renderMethodCards();
            });
            wrap.appendChild(card);
        });
        updateDiscountModeUi();
    }

    function updateDiscountModeUi() {
        const m = selectedMethod();
        const group = el('omDiscountModeGroup');
        group.style.display = m && m.isSystem ? '' : 'none';
        if (!(m && m.isSystem)) discountMode = 'amount';
        el('omModeAmount').classList.toggle('active', discountMode === 'amount');
        el('omModePercent').classList.toggle('active', discountMode === 'percent');
        el('omPaymentAmount').placeholder = discountMode === 'percent' ? '%' : 'Tutar';
    }

    function effectiveTotals() {
        let total = 0, paid = 0;
        if (order) {
            order.items.forEach(i => {
                if (i.status === 1) return;
                if (mode === 'closed' && draftCancels.some(c => c.orderItemId === i.id)) return;
                total += i.lineTotal;
            });
            order.payments.forEach(p => {
                if (mode === 'closed' && removePayments.some(r => r.paymentId === p.id)) return;
                paid += p.amount;
            });
        }
        addPayments.forEach(a => paid += a.amount);
        const draftTotal = draft.reduce((s, d) => s + d.price * d.quantity, 0);
        return { total: total + (mode === 'closed' ? draftTotal : 0), draftTotal, paid };
    }

    function renderPayments() {
        const body = el('omPaymentsBody');
        body.innerHTML = '';
        if (!order && !addPayments.length) return;

        (order ? order.payments : []).forEach(p => {
            const removed = mode === 'closed' && removePayments.some(r => r.paymentId === p.id);
            const tr = document.createElement('tr');
            if (removed) tr.className = 'text-decoration-line-through text-muted';

            const methodTd = document.createElement('td');
            if (mode === 'closed' && !removed && !readOnly) {
                const sel = document.createElement('select');
                sel.className = 'form-select form-select-sm';
                sel.style.maxWidth = '150px';
                sel.innerHTML = paymentMethods.map(m =>
                    `<option value="${m.id}"${m.id === (changeMethods[p.id] ?? p.paymentMethodId) ? ' selected' : ''}>${esc(m.name)}</option>`).join('');
                sel.addEventListener('change', () => {
                    const v = parseInt(sel.value, 10);
                    if (v === p.paymentMethodId) delete changeMethods[p.id];
                    else changeMethods[p.id] = v;
                });
                methodTd.appendChild(sel);
            } else {
                methodTd.textContent = p.paymentMethodName + (p.isDiscount ? ' (indirim)' : '');
            }

            const amountTd = document.createElement('td');
            amountTd.className = 'text-end';
            amountTd.textContent = formatMoney(p.amount);

            const actionTd = document.createElement('td');
            actionTd.className = 'text-end';
            if (!readOnly) {
                const btn = document.createElement('button');
                btn.className = `btn btn-sm ${removed ? 'btn-outline-secondary' : 'btn-outline-danger'} py-0`;
                btn.textContent = removed ? 'geri al' : 'Sil';
                btn.addEventListener('click', async () => {
                    if (removed) {
                        removePayments = removePayments.filter(r => r.paymentId !== p.id);
                        renderPayments(); renderTotals();
                        return;
                    }
                    // Payment deletion asks NO reason — only a Bootstrap confirm (§5.6).
                    if (!await confirmDialog(`${formatMoney(p.amount)} tutarındaki ödeme silinecek.`, 'Ödeme Silme')) return;
                    if (mode === 'live') {
                        try {
                            order = await postJson('/Orders/RemovePayment', { paymentId: p.id });
                            renderAll();   // selection state survives: badges re-applied from selUnits
                            showToast('Ödeme silindi.');
                            if (onChanged) onChanged();
                        } catch (e) { showToast(e.message, 'error'); }
                    } else {
                        removePayments.push({ paymentId: p.id });
                        delete changeMethods[p.id];
                        renderPayments(); renderTotals();
                    }
                });
                actionTd.appendChild(btn);
            }

            tr.append(methodTd, amountTd, actionTd);
            body.appendChild(tr);
        });

        addPayments.forEach((a, idx) => {
            const tr = document.createElement('tr');
            tr.className = 'table-info';
            tr.innerHTML = `<td></td><td class="text-end"></td><td class="text-end"></td>`;
            tr.children[0].textContent = `${a.methodName} (taslak)`;
            tr.children[1].textContent = formatMoney(a.amount);
            const btn = document.createElement('button');
            btn.className = 'btn btn-sm btn-outline-danger py-0';
            btn.textContent = 'Kaldır';
            btn.addEventListener('click', () => { addPayments.splice(idx, 1); renderPayments(); renderTotals(); });
            tr.children[2].appendChild(btn);
            body.appendChild(tr);
        });
    }

    // ─── Totals + buttons ────────────────────────────────────────────────────

    function hasClosedDraftChanges() {
        return draft.length || draftCancels.length || removePayments.length ||
            Object.keys(changeMethods).length || addPayments.length;
    }

    function renderTotals() {
        const t = effectiveTotals();

        if (mode === 'live') {
            const total = order ? order.totalAmount : 0;
            const paid = order ? order.paidAmount : 0;
            el('omTotal').textContent = formatMoney(total);
            el('omPaid').textContent = formatMoney(paid);
            el('omRemaining').textContent = formatMoney(total - paid);
            el('omDraftTotal').textContent = formatMoney(t.draftTotal);
            el('omDraftInfo').style.display = t.draftTotal > 0 ? '' : 'none';
            el('omSaveBtn').disabled = draft.length === 0;
            el('omCloseOrderBtn').style.display = '';
            el('omCloseOrderBtn').disabled = !order || order.remainingAmount !== 0;
        } else {
            el('omTotal').textContent = formatMoney(t.total);
            el('omPaid').textContent = formatMoney(t.paid);
            el('omRemaining').textContent = formatMoney(t.total - t.paid);
            el('omDraftInfo').style.display = 'none';
            el('omSaveBtn').disabled = readOnly || !hasClosedDraftChanges();
            el('omCloseOrderBtn').style.display = 'none';
        }
    }

    function refreshTables() {
        renderItems();
        renderTotals();
    }

    function renderAll() {
        el('omNameRow').style.display = mode === 'live' ? '' : 'none';
        el('omSaveNameBtn').style.display = mode === 'live' && order ? '' : 'none';
        if (mode === 'live' && order) el('omOrderName').value = order.name || '';
        el('omNoOrderHint').style.display = mode === 'live' && !order ? '' : 'none';
        el('omPaymentsSection').style.display = (mode === 'live' && !order) ? 'none' : '';
        el('omPaymentAmount').disabled = readOnly;
        el('omPayAllBtn').disabled = readOnly;
        el('omAddPaymentBtn').disabled = readOnly;

        renderPicker();
        refreshTables();
        renderMethodCards();
        renderPayments();
    }

    // ─── Wire up static buttons (once) ───────────────────────────────────────

    function init() {
        el('omModeAmount').addEventListener('click', () => { discountMode = 'amount'; updateDiscountModeUi(); });
        el('omModePercent').addEventListener('click', () => { discountMode = 'percent'; updateDiscountModeUi(); });

        el('omSaveBtn').addEventListener('click', async () => {
            try {
                if (mode === 'live') {
                    if (!table || !draft.length) return;
                    order = await postJson('/Orders/SaveDraft', {
                        tableId: table.id,
                        name: el('omOrderName').value.trim() || null,
                        items: draft.map(d => ({ productId: d.productId, quantity: d.quantity }))
                    });
                    draft = [];
                    // Draft rows are gone; keep persisted-item selections (state survives renders).
                    [...selUnits.keys()].filter(k => k.startsWith('d')).forEach(k => selUnits.delete(k));
                    saveSelection();
                    pickerGroups = await getJson('/Orders/ProductPicker');
                    renderAll();
                    showToast('Sipariş kaydedildi.');
                } else {
                    await postJson('/Orders/SaveClosedEdit', {
                        orderId: order.id,
                        addItems: draft.map(d => ({ productId: d.productId, quantity: d.quantity })),
                        cancelItems: draftCancels,
                        removePayments: removePayments,
                        changePaymentMethods: Object.entries(changeMethods)
                            .map(([paymentId, paymentMethodId]) => ({ paymentId: parseInt(paymentId, 10), paymentMethodId })),
                        // FIXED: Pass allocations mapped out directly from the collection
                        addPayments: addPayments.map(a => ({
                            paymentMethodId: a.methodId,
                            amount: a.amount,
                            allocations: a.allocations || []
                        }))
                    });
                    clearSelectionStorage();   // correction saved — the modal closes for good
                    bsModal.hide();
                    showToast('Düzeltme kaydedildi.');
                }
                if (onChanged) onChanged();
            } catch (e) {
                showToast(e.message || 'Kaydedilemedi.', 'error');
            }
        });

        el('omPayAllBtn').addEventListener('click', () => {
            const t = effectiveTotals();
            const remaining = mode === 'live'
                ? (order ? order.remainingAmount : 0)
                : t.total - t.paid;
            if (remaining > 0) el('omPaymentAmount').value = remaining.toFixed(2);
        });

        el('omAddPaymentBtn').addEventListener('click', async () => {
            const raw = parseFloat(el('omPaymentAmount').value);
            if (!raw || raw <= 0) { showToast('Geçerli bir değer girin.', 'warning'); return; }
            const m = selectedMethod();
            if (!m) { showToast('Ödeme yöntemi seçin.', 'warning'); return; }

            // Discount percent mode: %X of the selected items' sum, or of the
            // remaining total when nothing is selected.
            let amount = raw;
            if (m.isSystem && discountMode === 'percent') {
                const t = effectiveTotals();
                const base = selectionSum() > 0
                    ? selectionSum()
                    : (mode === 'live' ? (order ? order.remainingAmount : 0) : t.total - t.paid);
                amount = Math.round(base * raw) / 100;
                if (amount <= 0) { showToast('Yüzde hesabı 0 tutar üretti.', 'warning'); return; }
            }

            // Rule B (visual): items whose FULL quantity is selected get struck by this payment.
            const markedIds = [];
            itemRows().forEach(r => {
                if (!r.isDraft && !r.draftCancelled && (selUnits.get(r.key) || 0) === r.quantity) {
                    markedIds.push(r.itemId);
                }
            });

            if (mode === 'live') {
                if (!order) { showToast('Önce siparişi kaydedin.', 'warning'); return; }
                try {
                    // Get the allocations mapped directly from the user's current selection
                    const allocations = selectedAllocations();

                    order = await postJson('/Orders/AddPayment', {
                        orderId: order.id,
                        paymentMethodId: m.id,
                        amount,
                        allocations: allocations // Matching the C# public List<PaymentAllocationDto>? Allocations
                    });
                    el('omPaymentAmount').value = '';
                    selUnits = new Map();
                    renderAll();
                    if (onChanged) onChanged();
                } catch (e) { showToast(e.message, 'error'); }
            } else {
                // FIXED: Populate allocations list for back-office corrections!
                const allocations = selectedAllocations();
                addPayments.push({
                    methodId: m.id,
                    amount,
                    methodName: m.name,
                    allocations: allocations // Added this mapping
                });
                el('omPaymentAmount').value = '';
                selUnits = new Map();
                refreshTables();
                renderPayments();
            }
        });

        el('omSaveNameBtn').addEventListener('click', async () => {
            if (!order || mode !== 'live') return;
            try {
                order = await postJson('/Orders/SetName', {
                    orderId: order.id, name: el('omOrderName').value.trim() || null
                });
                renderAll();
                if (onChanged) onChanged();   // floor plan shows the order name on the table
            } catch (e) { showToast(e.message, 'error'); }
        });

        el('omCloseOrderBtn').addEventListener('click', async () => {
            if (!order || mode !== 'live') return;
            if (!await confirmDialog('Siparişi kapatmak istediğinize emin misiniz?', 'Siparişi Kapat')) return;
            try {
                await postJson('/Orders/Close', { orderId: order.id });
                clearSelectionStorage();   // order closed — selection key is gone for good
                bsModal.hide();
                showToast('Sipariş kapatıldı.');
                if (onChanged) onChanged();
            } catch (e) { showToast(e.message, 'error'); }
        });

        el('orderModal').addEventListener('hidden.bs.modal', () => {
            resetState();
            if (onChanged) onChanged();
        });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

    return {
        openForTable,
        openForClosed,
        set onChanged(cb) { onChanged = cb; }
    };
})();
