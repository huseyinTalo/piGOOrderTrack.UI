function getAntiforgeryToken() {
    const input = document.querySelector('#antiforgeryForm input[name="__RequestVerificationToken"]');
    return input ? input.value : '';
}

async function postJson(url, body) {
    const response = await fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'X-CSRF-TOKEN': getAntiforgeryToken()
        },
        body: JSON.stringify(body ?? {})
    });

    const data = await response.json().catch(() => null);

    if (!response.ok) {
        const error = (data && data.error) || 'İşlem başarısız oldu.';
        throw new Error(error);
    }

    return data;
}

// App-wide display formats: dd/MM/yyyy and HH:mm (seconds irrelevant). DB values stay untouched.
function formatDate(value) {
    const d = value instanceof Date ? value : new Date(value);
    if (isNaN(d)) return '';
    const p = n => String(n).padStart(2, '0');
    return `${p(d.getDate())}/${p(d.getMonth() + 1)}/${d.getFullYear()}`;
}

function formatTime(value) {
    const d = value instanceof Date ? value : new Date(value);
    if (isNaN(d)) return '';
    const p = n => String(n).padStart(2, '0');
    return `${p(d.getHours())}:${p(d.getMinutes())}`;
}

function formatDateTime(value) {
    const dateStr = formatDate(value);
    return dateStr ? `${dateStr} ${formatTime(value)}` : '';
}

// Elapsed duration as HH:mm (the single exception to the dd/MM/yyyy HH:mm rule — used by the table occupancy timer)
function formatDuration(fromValue) {
    const from = fromValue instanceof Date ? fromValue : new Date(fromValue);
    if (isNaN(from)) return '';
    const totalMinutes = Math.max(0, Math.floor((Date.now() - from.getTime()) / 60000));
    const p = n => String(n).padStart(2, '0');
    return `${p(Math.floor(totalMinutes / 60))}:${p(totalMinutes % 60)}`;
}

// Value string for <input type="datetime-local"> from a Date (local time, minute precision)
function toLocalInputValue(date) {
    const d = date instanceof Date ? date : new Date(date);
    const p = n => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

// Hour-only pickers (24h, NO minutes): a date input + an hour <select> pair.
// fillHourSelect populates 00..23; hourRangeValue builds "yyyy-MM-ddTHH:00".
function fillHourSelect(sel, selectedHour) {
    sel.innerHTML = '';
    for (let h = 0; h < 24; h++) {
        const opt = document.createElement('option');
        opt.value = h;
        opt.textContent = String(h).padStart(2, '0');
        if (h === selectedHour) opt.selected = true;
        sel.appendChild(opt);
    }
}

function hourRangeValue(dateInputId, hourSelectId) {
    const date = document.getElementById(dateInputId).value;
    if (!date) return '';
    const hour = String(parseInt(document.getElementById(hourSelectId).value, 10) || 0).padStart(2, '0');
    return `${date}T${hour}:00`;
}

function toDateInputValue(date) {
    const d = date instanceof Date ? date : new Date(date);
    const p = n => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

// Floor-plan label font: computed from the table's LOGICAL box so it stays valid
// under CSS scale(): clamp(11px, min(w,h) * 0.20, 24px); long names drop one step.
// Sized so the two-line label (bold name + timer) fits the 160×110 default box.
function tableLabelFont(w, h, name) {
    let size = Math.max(11, Math.min(24, Math.min(w, h) * 0.20));
    if (name && name.length > 12) size = Math.max(11, size - 4);
    return Math.round(size);
}

// ─── Color helpers ───────────────────────────────────────────────────────────

// Readable text color for a hex background: light bg → dark text, dark bg → light text.
function contrastText(hex) {
    if (!hex || !/^#[0-9a-fA-F]{6}$/.test(hex)) return '';
    const r = parseInt(hex.substr(1, 2), 16);
    const g = parseInt(hex.substr(3, 2), 16);
    const b = parseInt(hex.substr(5, 2), 16);
    // Relative luminance (WCAG-ish, gamma-simplified)
    const lum = 0.299 * r + 0.587 * g + 0.114 * b;
    return lum > 150 ? '#212529' : '#ffffff';
}

// Paint an element with a background color and auto-contrast text; no-op when color empty.
function paintCard(el, color) {
    if (!color) return;
    el.style.background = color;
    el.style.borderColor = color;
    el.style.color = contrastText(color);
}

// ─── Month-range defaults (date pickers default to the FULL current month) ──

function monthRange(now) {
    now = now || new Date();
    const first = new Date(now.getFullYear(), now.getMonth(), 1);
    const last = new Date(now.getFullYear(), now.getMonth() + 1, 0);   // day 0 of next month = last day
    return { first, last };
}

// ─── Drag & drop row sorting (hand-written, no library; mouse + touch) ──────
// makeSortable(tbody, { canSort: () => bool, onBlocked: () => void, onChange: () => void })
// Rows must carry data-id; the drag starts ONLY from a `.drag-handle` element so
// buttons/links inside the row stay clickable. Pointer Events (works on touch);
// a floating GHOST clone follows the pointer, the original row becomes the
// dashed PLACEHOLDER showing the drop position, and the page auto-scrolls when
// dragging near the viewport's top/bottom edge.
function makeSortable(tbody, options) {
    options = options || {};
    let dragging = false;

    tbody.addEventListener('pointerdown', e => {
        const handle = e.target.closest('.drag-handle');
        if (!handle || dragging) return;
        if (options.canSort && !options.canSort()) {
            if (options.onBlocked) options.onBlocked();
            return;
        }
        const row = handle.closest('tr');
        if (!row || row.parentElement !== tbody) return;

        e.preventDefault();
        dragging = true;

        // Placeholder = the original row, faded + dashed; it is moved through
        // the table during the drag, so it IS the visible drop indicator.
        row.classList.add('drag-placeholder');

        // Ghost = fixed-position clone following the pointer.
        const rect = row.getBoundingClientRect();
        const ghost = document.createElement('table');
        ghost.className = tbody.closest('table')?.className || '';
        ghost.classList.add('drag-ghost');
        const ghostBody = document.createElement('tbody');
        const clone = row.cloneNode(true);
        clone.classList.remove('drag-placeholder');
        // Freeze the column widths so the ghost matches the real row.
        [...clone.children].forEach((td, i) => {
            const src = row.children[i];
            if (src) td.style.width = `${src.getBoundingClientRect().width}px`;
        });
        ghostBody.appendChild(clone);
        ghost.appendChild(ghostBody);
        ghost.style.width = `${rect.width}px`;
        ghost.style.left = `${rect.left}px`;
        document.body.appendChild(ghost);

        const grabOffsetY = e.clientY - rect.top;
        const pointerId = e.pointerId;
        let lastClientX = e.clientX;
        let lastClientY = e.clientY;
        let scrollTimer = null;

        function positionGhost(clientY) {
            ghost.style.top = `${clientY - grabOffsetY}px`;
        }
        positionGhost(e.clientY);

        // Move the dragged row before `ref` ONLY if that changes its position.
        // CRITICAL: insertBefore = remove + re-insert per spec, and removing the
        // row (which contains the capturing handle) RELEASES pointer capture —
        // a no-op insert every frame killed the drag after its first move.
        function moveRowBefore(ref) {
            if (row.nextSibling === ref) return;          // already there
            if (ref === row) return;
            tbody.insertBefore(row, ref);
        }

        function placeRowAt(clientX, clientY) {
            // Primary: hit-test the element actually under the pointer — this shares
            // the pointer's own coordinate space by construction, so scroll/transform
            // offsets can't desynchronize it. The ghost is pointer-events:none and
            // never intercepts. Band = the target row's FULL height.
            const under = document.elementFromPoint(clientX, clientY);
            let target = under && under.closest ? under.closest('tr[data-id]') : null;
            if (target === row) return;                   // pointer over the dragged row itself: position is correct
            if (target && (target.parentElement !== tbody || target.style.display === 'none')) target = null;

            if (target) {
                const r = target.getBoundingClientRect();
                if (clientY < r.top + r.height / 2) moveRowBefore(target);
                else moveRowBefore(target.nextSibling);
                return;
            }

            // Fallback (pointer outside the table / over other UI): rect scan + end clamps.
            const rows = [...tbody.querySelectorAll('tr[data-id]')].filter(r => r !== row && r.style.display !== 'none');
            for (const other of rows) {
                const r = other.getBoundingClientRect();
                if (clientY > r.top && clientY < r.bottom) {
                    const mid = r.top + r.height / 2;
                    if (clientY < mid) moveRowBefore(other);
                    else moveRowBefore(other.nextSibling);
                    return;
                }
            }
            if (rows.length) {
                if (clientY <= rows[0].getBoundingClientRect().top) moveRowBefore(rows[0]);
                else if (clientY >= rows[rows.length - 1].getBoundingClientRect().bottom) moveRowBefore(rows[rows.length - 1].nextSibling);
            }
        }

        // Auto-scroll while the pointer sits near the viewport's top/bottom edge.
        const EDGE = 60, STEP = 14;
        function autoScrollTick() {
            let dy = 0;
            if (lastClientY < EDGE) dy = -STEP * (1 - lastClientY / EDGE);
            else if (lastClientY > window.innerHeight - EDGE) dy = STEP * (1 - (window.innerHeight - lastClientY) / EDGE);
            if (dy) {
                window.scrollBy(0, dy);
                placeRowAt(lastClientX, lastClientY);   // re-evaluate drop position after scroll
            }
            scrollTimer = requestAnimationFrame(autoScrollTick);
        }
        scrollTimer = requestAnimationFrame(autoScrollTick);

        // Listeners live on DOCUMENT, not the handle: moving the row with
        // insertBefore detaches+reattaches it, which releases pointer capture,
        // so handle-scoped listeners go deaf after the first move. Document
        // receives the events regardless of capture; filter by pointerId.
        try { handle.setPointerCapture(pointerId); } catch { }

        const onMove = ev => {
            if (ev.pointerId !== pointerId) return;
            ev.preventDefault();
            lastClientX = ev.clientX;
            lastClientY = ev.clientY;
            positionGhost(ev.clientY);
            placeRowAt(ev.clientX, ev.clientY);
            // Re-take capture (released whenever the row is re-inserted) so touch
            // gestures keep routing to us instead of becoming a scroll.
            try { if (!handle.hasPointerCapture(pointerId)) handle.setPointerCapture(pointerId); } catch { }
        };
        const onUp = ev => {
            if (ev.pointerId !== pointerId) return;
            cancelAnimationFrame(scrollTimer);
            ghost.remove();
            row.classList.remove('drag-placeholder');
            dragging = false;
            document.removeEventListener('pointermove', onMove);
            document.removeEventListener('pointerup', onUp);
            document.removeEventListener('pointercancel', onUp);
            if (options.onChange) options.onChange();
        };
        document.addEventListener('pointermove', onMove);
        document.addEventListener('pointerup', onUp);
        document.addEventListener('pointercancel', onUp);
    });
}

function formatMoney(value) {
    return Number(value).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' ₺';
}

// ─── Dialog policy: Bootstrap 5 only (no SweetAlert2, no native confirm/alert) ───

// Success/info notifications as Bootstrap toasts.
function showToast(message, variant) {
    const container = document.getElementById('appToastContainer');
    if (!container) { alert(message); return; }
    const bg = variant === 'error' ? 'text-bg-danger' : variant === 'warning' ? 'text-bg-warning' : 'text-bg-success';
    const el = document.createElement('div');
    el.className = `toast align-items-center border-0 ${bg}`;
    el.setAttribute('role', 'alert');
    el.innerHTML = `
        <div class="d-flex">
            <div class="toast-body"></div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
        </div>`;
    el.querySelector('.toast-body').textContent = message;
    container.appendChild(el);
    const toast = new bootstrap.Toast(el, { delay: 3000 });
    el.addEventListener('hidden.bs.toast', () => el.remove());
    toast.show();
}

// Destructive-action confirmation as a reusable Bootstrap modal.
// Without options: resolves true/false. With options.input: resolves the entered
// text (validated against options.minLength) or null when cancelled.
function confirmDialog(message, title, options) {
    options = options || {};
    return new Promise(resolve => {
        const modalEl = document.getElementById('appConfirmModal');
        if (!modalEl) { resolve(confirm(message) ? (options.input ? '' : true) : (options.input ? null : false)); return; }
        modalEl.querySelector('.confirm-title').textContent = title || 'Onay';
        modalEl.querySelector('.confirm-message').textContent = message;

        const input = modalEl.querySelector('.confirm-input');
        const inputError = modalEl.querySelector('.confirm-input-error');
        input.style.display = options.input ? '' : 'none';
        inputError.style.display = 'none';
        input.value = '';
        input.placeholder = options.placeholder || '';

        const okBtn = modalEl.querySelector('.confirm-ok');
        const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
        let settled = false;

        const onOk = () => {
            if (options.input) {
                const value = input.value.trim();
                if (options.minLength && value.length < options.minLength) {
                    inputError.textContent = `Açıklama en az ${options.minLength} karakter olmalıdır.`;
                    inputError.style.display = '';
                    return;   // keep the modal open
                }
                settled = true; modal.hide(); resolve(value);
            } else {
                settled = true; modal.hide(); resolve(true);
            }
        };
        const onHidden = () => {
            okBtn.removeEventListener('click', onOk);
            modalEl.removeEventListener('hidden.bs.modal', onHidden);
            if (!settled) resolve(options.input ? null : false);
        };
        okBtn.addEventListener('click', onOk);
        modalEl.addEventListener('hidden.bs.modal', onHidden);
        modal.show();
    });
}

// Forms marked with data-confirm="..." use the Bootstrap confirm modal instead of native confirm().
document.addEventListener('submit', async e => {
    const form = e.target.closest('form[data-confirm]');
    if (!form || form.dataset.confirmed === 'true') return;
    e.preventDefault();
    if (await confirmDialog(form.dataset.confirm, form.dataset.confirmTitle || 'Silme Onayı')) {
        form.dataset.confirmed = 'true';
        form.requestSubmit();
    }
});

async function getJson(url) {
    const response = await fetch(url);
    if (!response.ok) {
        return null;
    }
    return response.json();
}

// ─── List view state (sort + filter) mirrored to the URL query string ───────
// Keeps CRUD list sorting/filtering alive across page loads and Create/Edit/
// Delete redirects, and makes the filtered list URL shareable (§5.18).
// Contract: ?cat=<categoryId>&sort=<key>&dir=<asc|desc>  — empty params omitted.
function listState(defaults) {
    defaults = defaults || {};
    const state = {
        sort: defaults.sort || 'order',
        dir: defaults.dir || 'asc',
        cat: ''
    };

    // Read the current URL into `state` (call once, before the first render).
    function read() {
        const p = new URLSearchParams(location.search);
        const sort = p.get('sort');
        const dir = p.get('dir');
        const cat = p.get('cat');
        if (sort) state.sort = sort;
        if (dir === 'asc' || dir === 'desc') state.dir = dir;
        if (cat) state.cat = cat;
        return state;
    }

    // Write `state` back to the URL WITHOUT adding a history entry, so the
    // browser Back button still leaves the page instead of undoing sort clicks.
    function write() {
        const p = new URLSearchParams();
        if (state.cat) p.set('cat', state.cat);
        if (state.sort && state.sort !== (defaults.sort || 'order')) p.set('sort', state.sort);
        if (state.dir && state.dir !== (defaults.dir || 'asc')) p.set('dir', state.dir);
        const qs = p.toString();
        history.replaceState(null, '', qs ? `${location.pathname}?${qs}` : location.pathname);
    }

    // Current path+query, for round-tripping through a POST/redirect.
    function returnUrl() {
        return location.pathname + location.search;
    }

    // Stamp every Edit/Details/Create link and every Delete form with the
    // current view state so the controller can redirect back to it.
    // Re-runnable: call again after any partial re-render.
    function decorateLinks(root) {
        const url = returnUrl();
        (root || document).querySelectorAll('a[data-keep-state]').forEach(a => {
            const href = new URL(a.getAttribute('href'), location.origin);
            href.searchParams.set('returnUrl', url);
            a.setAttribute('href', href.pathname + href.search);
        });
        (root || document).querySelectorAll('form[data-keep-state]').forEach(f => {
            let input = f.querySelector('input[name="returnUrl"]');
            if (!input) {
                input = document.createElement('input');
                input.type = 'hidden';
                input.name = 'returnUrl';
                f.appendChild(input);
            }
            input.value = url;
        });
    }

    return { state, read, write, returnUrl, decorateLinks };
}

// Warn before leaving a list with unsaved drag-reordering (§5.16).
function guardUnsaved(isDirty) {
    window.addEventListener('beforeunload', e => {
        if (isDirty()) { e.preventDefault(); e.returnValue = ''; }
    });
}
