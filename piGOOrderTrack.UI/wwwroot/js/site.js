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
