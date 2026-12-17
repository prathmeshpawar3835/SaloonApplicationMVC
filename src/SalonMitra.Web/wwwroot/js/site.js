// Behaviour is wired through data- attributes so the content security policy can forbid inline script.
const sidebar = document.getElementById('sidebar');
if (sidebar) {
    const mobile = window.matchMedia('(max-width: 991.98px)');
    const drawerButtons = document.querySelectorAll('[data-toggle="sidebar"]');
    const background = document.querySelectorAll('.skip-main, .topbar, #main-content, .bottom-nav');
    let opener;

    function setDrawer(open) {
        sidebar.classList.toggle('open', open);
        sidebar.inert = mobile.matches && !open;
        background.forEach(element => element.inert = open);
        drawerButtons.forEach(button => {
            if (button.hasAttribute('aria-expanded')) button.setAttribute('aria-expanded', String(open));
        });
        if (open) {
            sidebar.setAttribute('role', 'dialog');
            sidebar.setAttribute('aria-modal', 'true');
            sidebar.querySelector('.drawer-close').focus();
        } else {
            sidebar.removeAttribute('role');
            sidebar.removeAttribute('aria-modal');
            if (mobile.matches) opener?.focus();
            opener = undefined;
        }
    }

    setDrawer(false);
    mobile.addEventListener('change', () => setDrawer(false));
    drawerButtons.forEach(button => button.addEventListener('click', () => {
        if (!mobile.matches) return;
        const open = !sidebar.classList.contains('open');
        if (open) opener = button;
        setDrawer(open);
    }));
    sidebar.addEventListener('keydown', event => {
        if (!sidebar.classList.contains('open')) return;
        if (event.key === 'Escape') setDrawer(false);
        if (event.key !== 'Tab') return;
        const items = [...sidebar.querySelectorAll('button, a[href], summary, input')].filter(item => item.getClientRects().length);
        const first = items[0];
        const last = items.at(-1);
        if (event.shiftKey && document.activeElement === first) {
            event.preventDefault();
            last?.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
            event.preventDefault();
            first?.focus();
        }
    });

    const filterControls = sidebar.querySelector('[data-menu-filter]');
    const menu = sidebar.querySelector('#main-navigation');
    if (filterControls && menu) {
        const input = filterControls.querySelector('input');
        const empty = filterControls.querySelector('[role="status"]');
        const groups = [...menu.querySelectorAll('details')];
        const links = [...menu.querySelectorAll('a')];
        let groupStates;
        const normalize = value => value.normalize('NFC').trim().toLocaleLowerCase(document.documentElement.lang);

        function filterMenu() {
            const term = normalize(input.value);
            if (term && !groupStates) groupStates = groups.map(group => group.open);
            links.forEach(link => link.hidden = term !== '' && !normalize(link.textContent).includes(term));
            groups.forEach((group, index) => {
                group.hidden = !!term && !group.querySelector('a:not([hidden])');
                if (term) group.open = !group.hidden;
                else if (groupStates) group.open = groupStates[index];
            });
            if (!term) groupStates = undefined;
            empty.hidden = !term || links.some(link => !link.hidden);
        }

        input.addEventListener('input', filterMenu);
        input.addEventListener('keydown', event => {
            if (event.key !== 'Escape' || !input.value) return;
            event.stopPropagation();
            input.value = '';
            filterMenu();
        });
        document.querySelector('.collapse-btn')?.addEventListener('click', () => {
            input.value = '';
            filterMenu();
        });
        filterControls.hidden = false;
    }
}

document.addEventListener('click', e => {
    if (e.target.closest('[data-print]')) window.print();
    const open = e.target.closest('[data-modal]');
    if (open) document.querySelector(open.dataset.modal)?.showModal();
    if (e.target.closest('[data-modal-close]')) e.target.closest('dialog').close();
    // A click on the dimmed area outside the form closes it.
    if (e.target.matches('dialog.modal-form')) e.target.close();
    if (e.target.closest('[data-dismiss]')) e.target.closest('.alert').remove();
});
// On narrow screens a table reads as cards, so each cell carries its column name.
function labelTables(root) {
    root.querySelectorAll('main table:not(.no-stack)').forEach(table => {
        const header = table.tHead?.rows[0] ?? [...table.rows].find(r => r.cells.length && [...r.cells].every(c => c.tagName === 'TH'));
        if (!header) return;
        header.classList.add('head');
        const names = [...header.cells].map(c => c.textContent.trim());
        table.classList.add('stack');
        for (const row of table.rows) {
            if (row === header) continue;
            [...row.cells].forEach((cell, i) => { if (names[i] && cell.colSpan === 1) cell.dataset.label = names[i]; });
        }
    });
}
labelTables(document);

const dashboard = document.querySelector('[data-dashboard-widgets]');
if (dashboard?.dataset.dashboardWidgets) {
    const key = 'salonmitra:dashboard:' + dashboard.dataset.dashboardWidgets;
    const widgets = [...dashboard.querySelectorAll('details[data-widget]')];
    try {
        const collapsed = new Set(JSON.parse(localStorage.getItem(key) || '[]'));
        widgets.forEach(widget => widget.open = !collapsed.has(widget.dataset.widget));
        dashboard.addEventListener('toggle', () => {
            try {
                localStorage.setItem(key, JSON.stringify(widgets.filter(widget => !widget.open).map(widget => widget.dataset.widget)));
            } catch {}
        }, true);
    } catch {}
}

const calendar = document.querySelector('[data-appointment-calendar]');
if (calendar) {
    let dragged;
    calendar.addEventListener('dragstart', event => {
        dragged = event.target.closest('[data-move-id]');
        if (dragged) event.dataTransfer.setData('text/plain', dragged.dataset.moveId);
    });
    calendar.addEventListener('dragover', event => {
        const day = event.target.closest('[data-drop-date]');
        if (!dragged || !day || dragged.closest('[data-drop-date]') === day) return;
        event.preventDefault();
        day.classList.add('is-drop-target');
    });
    calendar.addEventListener('dragleave', event => {
        const day = event.target.closest('[data-drop-date]');
        if (day && !day.contains(event.relatedTarget)) day.classList.remove('is-drop-target');
    });
    calendar.addEventListener('drop', event => {
        const day = event.target.closest('[data-drop-date]');
        if (!day || !dragged) return;
        event.preventDefault();
        day.classList.remove('is-drop-target');
        if (dragged.closest('[data-drop-date]') === day) return;
        const form = [...document.querySelectorAll('[data-reschedule]')].find(item => item.dataset.reschedule === dragged.dataset.moveId);
        if (!form) return;
        form.elements.start.value = day.dataset.dropDate + 'T' + dragged.dataset.moveTime;
        form.requestSubmit();
    });
    calendar.addEventListener('dragend', () => {
        dragged = undefined;
        calendar.querySelectorAll('.is-drop-target').forEach(day => day.classList.remove('is-drop-target'));
    });
}

document.querySelector('[data-booking-branch]')?.addEventListener('change', event => {
    const url = new URL(window.location.href);
    url.searchParams.set('branchId', event.target.value);
    url.searchParams.delete('serviceIds');
    url.searchParams.delete('employeeId');
    window.location.assign(url);
});

const nearby = document.getElementById('directory-nearby');
if (nearby && 'geolocation' in navigator) {
    nearby.hidden = false;
    const locate = nearby.querySelector('[data-directory-locate]');
    const search = document.getElementById('directory-search');
    locate.addEventListener('click', () => {
        if (!search.reportValidity()) return;
        const error = nearby.querySelector('[data-location-error]');
        error.hidden = true;
        locate.disabled = true;
        navigator.geolocation.getCurrentPosition(({ coords }) => {
            nearby.elements.latitude.value = coords.latitude.toFixed(5);
            nearby.elements.longitude.value = coords.longitude.toFixed(5);
            const filters = new FormData(search);
            for (const name of ['q', 'city', 'category', 'maxPrice', 'minRating']) nearby.elements[name].value = filters.get(name);
            nearby.requestSubmit();
            locate.disabled = false;
        }, () => {
            error.hidden = false;
            locate.disabled = false;
        }, { maximumAge: 60000, timeout: 10000 });
    });
}

// Destructive actions ask first, in a dialog; other forms show progress and cannot be sent twice.
document.addEventListener('submit', e => {
    const form = e.target;
    const question = e.submitter?.dataset.confirm ?? form.dataset.confirm;
    if (question && !form.dataset.confirmed) {
        e.preventDefault();
        ask(question, () => { form.dataset.confirmed = '1'; form.requestSubmit(e.submitter); });
        return;
    }
    if (e.defaultPrevented) return;
    if (form.dataset.sent) { e.preventDefault(); return; }
    if ((form.method || '').toLowerCase() === 'post' && !form.hasAttribute('data-download')) {
        form.dataset.sent = '1';
        const bar = document.createElement('div');
        bar.className = 'busy-bar';
        document.body.appendChild(bar);
    }
});
// Coming back with the Back button must not leave a form locked.
window.addEventListener('pageshow', e => {
    if (e.persisted && document.querySelector('main .skeleton-card')) location.reload();
    document.querySelectorAll('form[data-sent]').forEach(f => delete f.dataset.sent);
    document.querySelectorAll('.busy-bar').forEach(b => b.remove());
});

function ask(question, yes) {
    const dialog = document.createElement('dialog');
    dialog.className = 'confirm';
    const text = document.createElement('p');
    text.textContent = question;
    const row = document.createElement('div');
    row.className = 'd-flex justify-content-end gap-2';
    for (const [label, style, action] of [['No', 'btn-outline-secondary', null], ['Yes', 'btn-primary', yes]]) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'btn ' + style;
        button.textContent = label;
        button.addEventListener('click', () => { dialog.close(); dialog.remove(); action?.(); });
        row.appendChild(button);
    }
    dialog.append(text, row);
    document.body.appendChild(dialog);
    dialog.showModal();
}

// Moving to another page shows placeholder cards in the content area until it arrives.
document.addEventListener('click', e => {
    const link = e.target.closest('a[href]');
    if (!link || e.defaultPrevented || e.ctrlKey || e.metaKey || e.shiftKey || link.target || link.hasAttribute('download') || link.hasAttribute('data-print')) return;
    const url = new URL(link.href, location.href);
    // Downloads and documents open without leaving the page, so they get no placeholder.
    if (/(format=|\/Pdf|\/Export|\/files\/|\.pdf|\.xlsx|\/receipt\/)/i.test(url.pathname + url.search)) return;
    if (url.origin !== location.origin || (url.pathname === location.pathname && url.search === location.search) || url.hash) return;
    const main = document.querySelector('main');
    if (!main) return;
    setTimeout(() => {
        if (document.visibilityState !== 'visible') return;
        const original = [...main.childNodes];
        main.replaceChildren(...[1, 2, 3].map(() => {
            const card = document.createElement('div');
            card.className = 'skeleton-card mb-3';
            card.setAttribute('aria-hidden', 'true');
            card.append(...[1, 2, 3].map(() => Object.assign(document.createElement('div'), { className: 'skeleton' })));
            return card;
        }));
        // If the page never changes (a download, a slow network), the content comes back.
        setTimeout(() => { if (main.querySelector('.skeleton-card')) main.replaceChildren(...original); }, 10000);
    }, 250);
});
document.querySelectorAll('.toasts .alert-success').forEach(t => setTimeout(() => t.remove(), 6000));


// Search and sort work on the rows already on the page.
document.addEventListener('input', e => {
    if (!e.target.dataset.filter) return;
    const term = e.target.value.toLowerCase();
    document.querySelectorAll(e.target.dataset.filter + ' tbody tr').forEach(row => row.hidden = !row.textContent.toLowerCase().includes(term));
});
// Help centre: filter the questions and hide topics left empty.
document.addEventListener('input', e => {
    if (!('helpSearch' in e.target.dataset)) return;
    const term = e.target.value.trim().toLowerCase();
    const scope = e.target.closest('.panel');
    let shown = 0;
    scope.querySelectorAll('.help-item').forEach(item => {
        const match = !term || item.textContent.toLowerCase().includes(term);
        item.hidden = !match;
        if (match) shown++;
        if (term && match) item.open = true; else if (!term) item.open = false;
    });
    scope.querySelectorAll('.help-topic').forEach(topic => topic.hidden = ![...topic.querySelectorAll('.help-item')].some(i => !i.hidden));
    const none = scope.querySelector('.help-none');
    if (none) none.hidden = shown > 0;
});
document.addEventListener('click', e => {
    const header = e.target.closest('table[data-sortable] thead th');
    if (!header) return;
    const table = header.closest('table');
    const index = header.cellIndex;
    const direction = header.dataset.direction === 'asc' ? -1 : 1;
    header.dataset.direction = direction === 1 ? 'asc' : 'desc';
    const value = row => row.cells[index].textContent.trim();
    [...table.tBodies[0].rows]
        .sort((a, b) => value(a).localeCompare(value(b), undefined, { numeric: true }) * direction)
        .forEach(row => table.tBodies[0].appendChild(row));
});
