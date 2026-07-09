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

function formatMoney(value) {
    return Number(value).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' ₺';
}

async function getJson(url) {
    const response = await fetch(url);
    if (!response.ok) {
        return null;
    }
    return response.json();
}
