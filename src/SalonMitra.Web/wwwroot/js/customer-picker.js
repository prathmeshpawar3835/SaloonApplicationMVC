// The find-or-add customer box. Type a mobile number or name; pick a match or add a new customer.
// Every detail is optional. The server finds or creates the customer when the form is saved.
// Fires a "change" event on the hidden id field when the choice changes, so a screen can react.
function setup(box) {
    const id = box.querySelector('[data-pick-id]');
    const q = box.querySelector('[data-pick-q]');
    const list = box.querySelector('[data-pick-list]');
    const chosen = box.querySelector('[data-pick-chosen]');
    const search = box.querySelector('[data-pick-search]');
    const fresh = box.querySelector('[data-pick-new]');
    const name = box.querySelector('[data-pick-name]');
    const mobile = box.querySelector('[data-pick-mobile]');
    const symbol = document.getElementById('pos')?.dataset.symbol || '₹';
    let timer, ticket = 0;

    const changed = () => id.dispatchEvent(new Event('change', { bubbles: true }));
    const show = text => {
        box.querySelector('[data-pick-label]').textContent = text;
        chosen.hidden = !text;
        search.hidden = !!text;
    };
    const describe = c => [c.name, c.mobile, c.points ? c.points + ' pts' : '', c.member ? 'Member' : '', c.due > 0 ? 'Owes ' + symbol + c.due.toFixed(2) : ''].filter(Boolean).join(' \u00B7 ');
    const clearNew = () => { name.value = ''; mobile.value = ''; fresh.hidden = true; };

    function pick(c) {
        id.value = c.id;
        clearNew();
        list.hidden = true;
        show(describe(c));
        changed();
    }
    function startNew(text) {
        id.value = '';
        const digits = text.replace(/[^0-9+]/g, '');
        const isNumber = digits.length >= 3 && digits.length >= text.replace(/\s/g, '').length - 1;
        mobile.value = isNumber ? digits : '';
        name.value = isNumber ? '' : text;
        fresh.hidden = false;
        list.hidden = true;
        q.value = '';
        show('New customer');
        (isNumber ? name : mobile).focus();
        changed();
    }
    function row(label, onPick, css) {
        const b = Object.assign(document.createElement('button'), { type: 'button', textContent: label, className: css || '' });
        b.setAttribute('role', 'option');
        b.addEventListener('click', onPick);
        list.appendChild(b);
    }

    q.addEventListener('input', () => {
        clearTimeout(timer);
        const text = q.value.trim();
        if (text.length < 2) { list.hidden = true; return; }
        timer = setTimeout(async () => {
            const mine = ++ticket;
            const found = await fetch(box.dataset.find + '?q=' + encodeURIComponent(text)).then(r => r.ok ? r.json() : []).catch(() => []);
            if (mine !== ticket) return;
            list.replaceChildren();
            found.forEach(c => row(describe(c), () => pick(c)));
            row('+ New customer: ' + text, () => startNew(text), 'new');
            list.hidden = false;
        }, 150);
    });
    q.addEventListener('keydown', e => {
        if (e.key === 'Enter') { e.preventDefault(); list.querySelector('button')?.click(); }
    });
    box.querySelector('[data-pick-clear]').addEventListener('click', () => {
        id.value = '';
        clearNew();
        show('');
        q.focus();
        changed();
    });

    // Show who is already chosen (a booking, a held bill, a link), or typed details that came back with the page.
    box.customerPicker = {
        async refresh() {
            if (name.value || mobile.value) { fresh.hidden = false; show('New customer'); return; }
            if (!id.value) { show(''); return; }
            const [c] = await fetch(box.dataset.find + '?id=' + id.value).then(r => r.ok ? r.json() : []).catch(() => []);
            if (c) show(describe(c));
        }
    };
    box.customerPicker.refresh();
}
document.querySelectorAll('[data-customer-picker]').forEach(setup);
