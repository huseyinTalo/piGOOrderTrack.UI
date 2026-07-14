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
// makeSortable(tbody, { canSort: () => bool, onChange: () => void })
// Rows must carry data-id. Uses Pointer Events so it works on touch devices.
function makeSortable(tbody, options) {
    options = options || {};
    let draggingRow = null;

    tbody.addEventListener('pointerdown', e => {
        const handle = e.target.closest('.drag-handle');
        if (!handle) return;
        if (options.canSort && !options.canSort()) {
            if (options.onBlocked) options.onBlocked();
            return;
        }
        const row = handle.closest('tr');
        if (!row || row.parentElement !== tbody) return;

        e.preventDefault();
        draggingRow = row;
        row.classList.add('dragging-row');
        try { handle.setPointerCapture(e.pointerId); } catch { }

        const onMove = ev => {
            if (!draggingRow) return;
            ev.preventDefault();
            // Find the row whose vertical middle the pointer is over
            const rows = [...tbody.querySelectorAll('tr')].filter(r => r !== draggingRow);
            for (const other of rows) {
                const rect = other.getBoundingClientRect();
                if (ev.clientY > rect.top && ev.clientY < rect.bottom) {
                    const mid = rect.top + rect.height / 2;
                    if (ev.clientY < mid) tbody.insertBefore(draggingRow, other);
                    else tbody.insertBefore(draggingRow, other.nextSibling);
                    break;
                }
            }
        };
        const onUp = () => {
            if (draggingRow) {
                draggingRow.classList.remove('dragging-row');
                draggingRow = null;
                if (options.onChange) options.onChange();
            }
            handle.removeEventListener('pointermove', onMove);
            handle.removeEventListener('pointerup', onUp);
            handle.removeEventListener('pointercancel', onUp);
        };
        handle.addEventListener('pointermove', onMove);
        handle.addEventListener('pointerup', onUp);
        handle.addEventListener('pointercancel', onUp);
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
