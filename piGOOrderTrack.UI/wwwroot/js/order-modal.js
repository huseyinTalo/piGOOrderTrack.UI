/*
 * Shared order modal (Views/Shared/_OrderModal.cshtml).
 * Two modes with the SAME component:
 *   - 'live':   open/append orders on the live floor plan. Draft items persist only on Kaydet
 *               (single transaction); payments / item cancel / close persist immediately (AJAX).
 *   - 'closed': 7-day back-office correction of a Closed order. EVERYTHING (item add/cancel,
 *               payment add/remove/method change) is drafted and applied atomically on Kaydet;
 *               the order stays Closed and Paid == Total is re-validated server-side.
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
    let draftCancelIds = [];    // closed mode: item ids marked cancelled
    let removePaymentIds = [];  // closed mode
    let changeMethods = {};     // closed mode: paymentId -> new methodId
    let addPayments = [];       // closed mode: [{methodId, amount, methodName}]

    let pickerGroups = null;
    let paymentMethods = null;
    let selectedMethodId = null;
    // Item rows selected in the ORDER ITEMS section (amount-fill convenience only).
    // Keys: "p<itemId>" for persisted items, "d<index>" for unsaved draft rows.
    let selectedItems = new Set();

    function esc(s) {
        return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function el(id) { return document.getElementById(id); }

    function resetState() {
        order = null;
        draft = [];
        draftCancelIds = [];
        removePaymentIds = [];
        changeMethods = {};
        addPayments = [];
        selectedItems = new Set();
        activeGroupKey = null;   // each modal open starts on the "★ Favoriler" tab
    }

    async function ensureLookups() {
        if (!pickerGroups) pickerGroups = await getJson('/Orders/ProductPicker') || [];
        if (!paymentMethods) {
            paymentMethods = await getJson('/Orders/PaymentMethods') || [];
            selectedMethodId = paymentMethods.length ? paymentMethods[0].id : null;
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
        if (!order) { alert('Sipariş yüklenemedi.'); return; }

        el('omTitle').textContent = `Masa: ${order.tableName}`;
        el('omSeats').style.display = 'none';
        el('omClosedBadge').style.display = '';
        el('omReadOnlyBadge').style.display = readOnly ? '' : 'none';
        el('omOrderName').value = order.name || '';

        renderAll();
        show();
    }

    function show() {
        bsModal = bsModal || new bootstrap.Modal(el('orderModal'));
        bsModal.show();
    }

    // ─── Picker: category tabs, "★ Favoriler" default ────────────────────────
    // All product cards live in ONE container; every card carries its group key
    // (data-group = category name or the Favoriler group). The active tab and the
    // visible cards are bound through that explicit key — never through indexes —
    // so switching tabs always shows exactly that category's products (and the
    // Favoriler tab only IsStarred products; soft-deleted products never arrive
    // from the server at all).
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

        // Default (or restore) active tab: "★ Favoriler" when present, else first group.
        if (!groups.find(g => g.groupName === activeGroupKey)) {
            const fav = groups.find(g => isFavGroup(g.groupName));
            activeGroupKey = fav ? fav.groupName : groups[0].groupName;
        }

        const cardsWrap = document.createElement('div');
        cardsWrap.className = 'd-flex flex-wrap gap-2';
        panes.appendChild(cardsWrap);

        groups.forEach(g => {
            // Tab
            const li = document.createElement('li');
            li.className = 'nav-item';
            const a = document.createElement('a');
            a.href = '#';
            a.className = 'nav-link';
            a.dataset.group = g.groupName;
            a.textContent = g.groupName;
            a.addEventListener('click', e => {
                e.preventDefault();
                activeGroupKey = g.groupName;
                applyPickerFilter();
            });
            li.appendChild(a);
            tabs.appendChild(li);

            // Cards of this group — tagged with the SAME key the tab carries
            g.products.forEach(p => {
                const card = document.createElement('div');
                card.className = 'product-card';
                card.dataset.group = g.groupName;
                card.dataset.categoryId = isFavGroup(g.groupName) ? '' : g.groupName;
                card.dataset.starred = isFavGroup(g.groupName) ? 'true' : 'false';
                card.innerHTML = `<div class="p-name"></div><div class="p-price"></div>` +
                    (p.trackStock ? `<div class="p-stock">Stok: ${p.stockQuantity}</div>` : '');
                card.querySelector('.p-name').textContent = p.name;
                card.querySelector('.p-price').textContent = formatMoney(p.price);
                card.addEventListener('click', () => addToDraft(p));
                cardsWrap.appendChild(card);
            });
        });

        applyPickerFilter();
    }

    // Show ONLY the cards whose data-group matches the active tab's key.
    function applyPickerFilter() {
        el('omCatTabs').querySelectorAll('.nav-link').forEach(a => {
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
        refreshItemsAndSummary();
    }

    // ─── Grouping helper (feeds the READ-ONLY summary) ───────────────────────

    function buildGroups() {
        const map = new Map(); // productId -> group
        const grp = (p, name, price) => {
            if (!map.has(p)) map.set(p, {
                productId: p, name, activeQty: 0, activeAmount: 0,
                draftQty: 0, draftAmount: 0, cancelledQty: 0,
                activeItemIds: [], draftCancelledIds: []
            });
            return map.get(p);
        };

        (order ? order.items : []).forEach(i => {
            const g = grp(i.productId, i.productName);
            if (i.status === 1) { g.cancelledQty += i.quantity; return; }
            if (mode === 'closed' && draftCancelIds.includes(i.id)) {
                g.draftCancelledIds.push(i.id);
                g.cancelledQty += i.quantity;
                return;
            }
            g.activeQty += i.quantity;
            g.activeAmount += i.lineTotal;
            g.activeItemIds.push(i.id);
        });

        draft.forEach(d => {
            const g = grp(d.productId, d.name);
            g.draftQty += d.quantity;
            g.draftAmount += d.price * d.quantity;
        });

        return [...map.values()].filter(g => g.activeQty || g.draftQty || g.draftCancelledIds.length || g.cancelledQty);
    }

    // ─── A) ORDER ITEMS (interactive): one row per item, ungrouped ───────────
    // Rows are selectable to prefill the payment amount (convenience only —
    // which item was paid is never recorded). Per-item cancel lives here (§5.6).

    function itemRows() {
        const rows = [];
        (order ? order.items : []).forEach(i => {
            const draftCancelled = mode === 'closed' && draftCancelIds.includes(i.id);
            rows.push({
                key: `p${i.id}`,
                itemId: i.id,
                name: i.productName,
                quantity: i.quantity,
                amount: i.lineTotal,
                cancelled: i.status === 1,
                draftCancelled,
                isDraft: false
            });
        });
        draft.forEach((d, idx) => {
            rows.push({
                key: `d${idx}`,
                draftIndex: idx,
                name: d.name,
                quantity: d.quantity,
                amount: d.price * d.quantity,
                cancelled: false,
                draftCancelled: false,
                isDraft: true
            });
        });
        return rows;
    }

    function renderItems() {
        const wrap = el('omItems');
        wrap.innerHTML = '';
        const rows = itemRows();

        if (!rows.length) {
            wrap.innerHTML = '<div class="list-group-item text-muted small">Henüz ürün yok.</div>';
            return;
        }

        rows.forEach(r => {
            const inactive = r.cancelled || r.draftCancelled;
            const row = document.createElement('div');
            row.className = 'list-group-item item-row d-flex align-items-center gap-2 py-1' +
                (selectedItems.has(r.key) ? ' selected' : '');

            const label = document.createElement('div');
            label.className = 'flex-grow-1' + (inactive ? ' text-decoration-line-through text-muted' : '');
            const draftNote = r.isDraft ? ' <span class="badge bg-info badge-draft">taslak</span>' : '';
            const cancelNote = r.cancelled ? ' <span class="badge bg-secondary badge-draft">iptal</span>'
                : r.draftCancelled ? ' <span class="badge bg-warning text-dark badge-draft">iptal (taslak)</span>' : '';
            label.innerHTML = `${esc(r.name)} ×${r.quantity} — <strong>${formatMoney(r.amount)}</strong>${draftNote}${cancelNote}`;
            row.appendChild(label);

            if (!readOnly && !r.cancelled) {
                if (r.isDraft) {
                    const minus = document.createElement('button');
                    minus.className = 'btn btn-sm btn-outline-danger py-0';
                    minus.textContent = '−';
                    minus.title = 'Taslaktan bir adet çıkar';
                    minus.addEventListener('click', e => {
                        e.stopPropagation();
                        const d = draft[r.draftIndex];
                        if (d && --d.quantity <= 0) draft.splice(r.draftIndex, 1);
                        selectedItems.delete(r.key);
                        refreshItemsAndSummary();
                    });
                    row.appendChild(minus);
                } else if (r.draftCancelled) {
                    const undo = document.createElement('button');
                    undo.className = 'btn btn-sm btn-outline-secondary py-0';
                    undo.textContent = 'geri al';
                    undo.addEventListener('click', e => {
                        e.stopPropagation();
                        draftCancelIds = draftCancelIds.filter(x => x !== r.itemId);
                        refreshItemsAndSummary();
                    });
                    row.appendChild(undo);
                } else {
                    const cancelBtn = document.createElement('button');
                    cancelBtn.className = 'btn btn-sm btn-outline-danger py-0';
                    cancelBtn.textContent = 'İptal';
                    cancelBtn.addEventListener('click', async e => {
                        e.stopPropagation();
                        if (mode === 'live') {
                            if (!confirm(`${r.name} kalemini iptal etmek istediğinize emin misiniz?`)) return;
                            try {
                                order = await postJson('/Orders/CancelItem', { orderItemId: r.itemId });
                                selectedItems.delete(r.key);
                                renderAll();
                                if (onChanged) onChanged();
                            } catch (err) { alert(err.message); }
                        } else {
                            draftCancelIds.push(r.itemId);
                            selectedItems.delete(r.key);
                            refreshItemsAndSummary();
                        }
                    });
                    row.appendChild(cancelBtn);
                }
            }

            if (!inactive) {
                row.addEventListener('click', () => {
                    if (selectedItems.has(r.key)) selectedItems.delete(r.key);
                    else selectedItems.add(r.key);
                    renderItems();
                    fillAmountFromSelection();
                });
            }

            wrap.appendChild(row);
        });
    }

    function fillAmountFromSelection() {
        let sum = 0;
        itemRows().forEach(r => {
            if (selectedItems.has(r.key) && !r.cancelled && !r.draftCancelled) sum += r.amount;
        });
        if (sum > 0) el('omPaymentAmount').value = sum.toFixed(2);
    }

    // ─── B) ORDER SUMMARY (READ-ONLY, additional section): grouped by product ─
    // No selection, no cancel, no interaction of any kind.

    function renderSummary() {
        const wrap = el('omSummary');
        wrap.innerHTML = '';
        const groups = buildGroups();

        if (!groups.length) {
            wrap.innerHTML = '<div class="list-group-item summary-row text-muted small">Henüz ürün yok.</div>';
            return;
        }

        groups.forEach(g => {
            const qty = g.activeQty + g.draftQty;
            if (!qty && !g.cancelledQty) return;
            const amount = g.activeAmount + g.draftAmount;
            const row = document.createElement('div');
            row.className = 'list-group-item summary-row py-1';
            const cancelledNote = g.cancelledQty ? ` <span class="text-muted small text-decoration-line-through">(+${g.cancelledQty} iptal)</span>` : '';
            const draftNote = g.draftQty ? ` <span class="badge bg-info badge-draft">+${g.draftQty} taslak</span>` : '';
            row.innerHTML = `<strong>${esc(g.name)}</strong> ×${qty} — <strong>${formatMoney(amount)}</strong>${draftNote}${cancelledNote}`;
            wrap.appendChild(row);
        });
    }

    function refreshItemsAndSummary() {
        renderItems();
        renderSummary();
        renderTotals();
    }

    // ─── Payments ────────────────────────────────────────────────────────────

    function renderMethodCards() {
        const wrap = el('omMethodCards');
        wrap.innerHTML = '';
        (paymentMethods || []).forEach(m => {
            const card = document.createElement('div');
            card.className = 'pay-method-card' + (m.id === selectedMethodId ? ' selected' : '');
            card.textContent = m.name;
            card.addEventListener('click', () => {
                selectedMethodId = m.id;
                renderMethodCards();
            });
            wrap.appendChild(card);
        });
    }

    function effectiveTotals() {
        // Total: persisted active items (minus closed-mode draft cancels) + draft additions
        let total = 0, paid = 0;
        if (order) {
            order.items.forEach(i => {
                if (i.status === 1) return;
                if (mode === 'closed' && draftCancelIds.includes(i.id)) return;
                total += i.lineTotal;
            });
            order.payments.forEach(p => {
                if (mode === 'closed' && removePaymentIds.includes(p.id)) return;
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
            const removed = mode === 'closed' && removePaymentIds.includes(p.id);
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
                methodTd.textContent = p.paymentMethodName;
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
                    if (mode === 'live') {
                        if (!confirm('Bu ödemeyi silmek istediğinize emin misiniz?')) return;
                        try {
                            order = await postJson('/Orders/RemovePayment', { paymentId: p.id });
                            renderAll();
                            if (onChanged) onChanged();
                        } catch (e) { alert(e.message); }
                    } else {
                        if (removed) removePaymentIds = removePaymentIds.filter(x => x !== p.id);
                        else { removePaymentIds.push(p.id); delete changeMethods[p.id]; }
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
        return draft.length || draftCancelIds.length || removePaymentIds.length ||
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
        renderItems();
        renderSummary();
        renderMethodCards();
        renderPayments();
        renderTotals();
    }

    // ─── Wire up static buttons (once) ───────────────────────────────────────

    function init() {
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
                    pickerGroups = await getJson('/Orders/ProductPicker'); // refresh stock counts
                    renderAll();
                } else {
                    await postJson('/Orders/SaveClosedEdit', {
                        orderId: order.id,
                        addItems: draft.map(d => ({ productId: d.productId, quantity: d.quantity })),
                        cancelItemIds: draftCancelIds,
                        removePaymentIds: removePaymentIds,
                        changePaymentMethods: Object.entries(changeMethods)
                            .map(([paymentId, paymentMethodId]) => ({ paymentId: parseInt(paymentId, 10), paymentMethodId })),
                        addPayments: addPayments.map(a => ({ paymentMethodId: a.methodId, amount: a.amount }))
                    });
                    bsModal.hide();
                }
                if (onChanged) onChanged();
            } catch (e) {
                alert(e.message || 'Kaydedilemedi.');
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
            const amount = parseFloat(el('omPaymentAmount').value);
            if (!amount || amount <= 0) { alert('Geçerli bir tutar girin.'); return; }
            if (!selectedMethodId) { alert('Ödeme yöntemi seçin.'); return; }

            if (mode === 'live') {
                if (!order) { alert('Önce siparişi kaydedin.'); return; }
                try {
                    order = await postJson('/Orders/AddPayment', {
                        orderId: order.id, paymentMethodId: selectedMethodId, amount
                    });
                    el('omPaymentAmount').value = '';
                    selectedItems = new Set();
                    renderAll();
                    if (onChanged) onChanged();
                } catch (e) { alert(e.message); }
            } else {
                const m = paymentMethods.find(x => x.id === selectedMethodId);
                addPayments.push({ methodId: selectedMethodId, amount, methodName: m ? m.name : '' });
                el('omPaymentAmount').value = '';
                selectedItems = new Set();
                renderItems(); renderSummary(); renderPayments(); renderTotals();
            }
        });

        el('omSaveNameBtn').addEventListener('click', async () => {
            if (!order || mode !== 'live') return;
            try {
                order = await postJson('/Orders/SetName', {
                    orderId: order.id, name: el('omOrderName').value.trim() || null
                });
                renderAll();
            } catch (e) { alert(e.message); }
        });

        el('omCloseOrderBtn').addEventListener('click', async () => {
            if (!order || mode !== 'live') return;
            if (!confirm('Siparişi kapatmak istediğinize emin misiniz?')) return;
            try {
                await postJson('/Orders/Close', { orderId: order.id });
                bsModal.hide();
                if (onChanged) onChanged();
            } catch (e) { alert(e.message); }
        });

        el('orderModal').addEventListener('hidden.bs.modal', () => {
            // Drafts are discarded — nothing was written unless Kaydet was pressed.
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
