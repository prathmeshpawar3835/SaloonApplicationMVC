// Totals always come from the server, so the screen and the saved invoice use the same arithmetic.
const pos = document.getElementById('pos');
const lines = document.getElementById('lines');
const template = document.getElementById('lineTemplate');
const totals = document.getElementById('totals');
const errorBox = document.getElementById('posError');
const offlineNotice = pos.querySelector('[data-pos-offline]');
const saveBill = pos.querySelector('[data-save-bill]');
let total = null;
let timer;
let latest = 0;

function renumber() {
    lines.querySelectorAll('[data-line]').forEach((line, i) =>
        line.querySelectorAll('[data-field]').forEach(f => f.name = `Items[${i}].${f.dataset.field}`));
}

function addItem(tile) {
    const same = [...lines.querySelectorAll('[data-line]')].find(l => l.dataset.key === tile.dataset.kind + tile.dataset.id);
    if (same) {
        const quantity = same.querySelector('[data-field="Quantity"]');
        quantity.value = Number(quantity.value) + 1;
    } else {
        lines.querySelector('.empty')?.remove();
        const line = template.content.firstElementChild.cloneNode(true);
        line.dataset.key = tile.dataset.kind + tile.dataset.id;
        line.querySelector('[data-title]').textContent = tile.dataset.name;
        line.querySelector('[data-field="Kind"]').value = tile.dataset.kind;
        line.querySelector('[data-field="ItemId"]').value = tile.dataset.id;
        lines.appendChild(line);
        renumber();
    }
    preview();
}

function show(label, value, css) {
    const row = document.createElement('div');
    if (css) row.className = css;
    row.append(Object.assign(document.createElement('span'), { textContent: label }),
        Object.assign(document.createElement('span'), { textContent: pos.dataset.symbol + value.toFixed(2) }));
    totals.appendChild(row);
}

function preview() {
    clearTimeout(timer);
    const ticket = ++latest;
    total = null;
    totals.replaceChildren();
    errorBox.textContent = '';
    if (!navigator.onLine || !lines.querySelector('[data-line]')) return;
    timer = setTimeout(async () => {
        let response;
        try {
            response = await fetch(pos.dataset.preview, { method: 'POST', body: new FormData(pos) });
        } catch {
            if (ticket === latest && navigator.onLine) errorBox.textContent = 'The bill could not be checked. Try again.';
            return;
        }
        const body = await response.json().catch(() => ({ error: 'Could not work out the total. Reload the page.' }));
        if (ticket !== latest) return;
        if (!response.ok || !Number.isFinite(body.total)) { errorBox.textContent = body.error || 'Check the bill.'; return; }
        total = body.total;
        show('Subtotal', body.subTotal);
        show('Discount', body.discount);
        show('Taxable', body.taxable);
        if (body.interState) show('IGST', body.igst);
        else { show('CGST', body.cgst); show('SGST', body.sgst); }
        show('Total', body.total, 'grand');
        if (body.advance > 0) { show('Advance already paid', body.advance); show('To collect now', body.total - body.advance, 'grand'); total = body.total - body.advance; }
    }, 200);
}

pos.addEventListener('click', e => {
    const tile = e.target.closest('[data-add]');
    if (tile) addItem(tile);
    if (e.target.closest('[data-remove]')) { e.target.closest('[data-line]').remove(); renumber(); preview(); }
    const full = e.target.closest('[data-full]');
    if (full) {
        if (total === null) return;
        pos.querySelectorAll('[data-pay]').forEach(p => p.value = 0);
        full.closest('.row').querySelector('[data-pay]').value = total.toFixed(2);
    }
});
pos.addEventListener('input', e => { if (e.target.closest('[data-line]') || ['InvoiceDiscount', 'DiscountPercent', 'CouponCode', 'RedeemPoints'].includes(e.target.name)) preview(); });
pos.addEventListener('change', e => { if (['CustomerId', 'UseMembership', 'InterState'].includes(e.target.name)) preview(); });
// Keyboard-wedge barcode scanners type the code and send Enter.
document.getElementById('barcode').addEventListener('keydown', e => {
    if (e.key !== 'Enter') return;
    e.preventDefault();
    const code = e.target.value.trim();
    const tile = [...pos.querySelectorAll('[data-barcode]')].find(t => t.dataset.barcode === code);
    errorBox.textContent = tile || !code ? '' : 'No product has that barcode.';
    if (tile) addItem(tile);
    e.target.value = '';
});
pos.addEventListener('submit', e => {
    if (!navigator.onLine) { e.preventDefault(); return; }
    if (!lines.querySelector('[data-line]')) { e.preventDefault(); errorBox.textContent = 'Add at least one item.'; }
});
function showConnection() {
    offlineNotice.hidden = navigator.onLine;
    saveBill.disabled = !navigator.onLine;
    pos.querySelector('[data-hold]').disabled = !navigator.onLine;
    preview();
}
window.addEventListener('online', showConnection);
window.addEventListener('offline', showConnection);
document.addEventListener('keydown', event => {
    if (!event.altKey || !event.shiftKey || event.ctrlKey || event.metaKey || event.code !== 'KeyB') return;
    if (document.querySelector('dialog[open]')) return;
    event.preventDefault();
    document.getElementById('barcode').focus();
});
showConnection();
// A held bill comes back as it was typed; prices and totals are worked out afresh.
const resume = pos.dataset.resume ? JSON.parse(pos.dataset.resume) : null;
if (resume) {
    const kinds = ['Service', 'Product', 'Membership'];
    for (const name of ['CustomerId', 'InvoiceDiscount', 'DiscountPercent', 'CouponCode']) if (resume[name]) pos.elements[name].value = resume[name];
    if (resume.RedeemPoints) pos.elements.RedeemPoints.value = resume.RedeemPoints;
    pos.querySelector('[type="checkbox"][name="InterState"]').checked = resume.InterState;
    for (const item of resume.Items) {
        const kind = kinds[item.Kind] ?? item.Kind;
        const tile = pos.querySelector(`[data-kind="${kind}"][data-id="${item.ItemId}"]`);
        if (!tile) { errorBox.textContent = 'An item on the held bill is no longer sold.'; continue; }
        addItem(tile);
        const line = [...lines.querySelectorAll('[data-line]')].find(l => l.dataset.key === kind + item.ItemId);
        line.querySelector('[data-field="Quantity"]').value = item.Quantity;
        line.querySelector('[data-field="Discount"]').value = item.Discount;
        line.querySelector('[data-field="EmployeeId"]').value = item.EmployeeId ?? '';
    }
    preview();
} else document.querySelectorAll('[data-prefill]').forEach(p => {
    const tile = pos.querySelector(`[data-kind="${p.dataset.prefillKind || 'Service'}"][data-id="${p.dataset.prefill}"]`);
    if (tile) addItem(tile);
});
