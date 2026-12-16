// Premium behaviour: collapsible sidebar, number counters, staggered entrance, toasts, searchable and paged tables.
// Everything is progressive: if this file fails to load the pages still work.
(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const body = document.body;

  // Sidebar collapse (desktop), remembered per browser.
  if (localStorage.getItem('sm_side') === '1') body.classList.add('side-collapsed');
  document.addEventListener('click', e => {
    if (e.target.closest('[data-collapse]')) {
      const on = body.classList.toggle('side-collapsed');
      localStorage.setItem('sm_side', on ? '1' : '0');
    }
    const menu = document.querySelector('.profile[open]');
    if (menu && !e.target.closest('.profile')) menu.removeAttribute('open');
    const preset = e.target.closest('[data-range]');
    if (preset) applyRange(preset);
  });
  document.addEventListener('keydown', e => { if (e.key === 'Escape') document.querySelector('.profile[open]')?.removeAttribute('open'); });

  // Stagger: each card/row gets an index used as animation delay.
  for (const parent of document.querySelectorAll('.stats, .kpis, .grid2, .grid3, .cards, .report-grid')) [...parent.children].forEach((c, i) => c.style.setProperty('--i', Math.min(i, 12)));

  // Number counters keep the printed format (symbol, grouping, decimals) and end on the exact original text.
  function count(el) {
    const text = el.textContent.trim();
    const m = text.match(/^([^\d-]*)(-?[\d,]+(?:\.\d+)?)(.*)$/);
    if (!m || reduced) return;
    const [, pre, num, post] = m;
    const target = parseFloat(num.replace(/,/g, ''));
    if (!isFinite(target) || Math.abs(target) < 2) return;
    const decimals = (num.split('.')[1] || '').length;
    const indian = /,\d{2},\d{3}/.test(num);
    const fmt = v => v.toLocaleString(indian ? 'en-IN' : 'en-US', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    const start = performance.now(), dur = 600;
    const step = now => {
      const t = Math.min(1, (now - start) / dur), eased = 1 - Math.pow(1 - t, 3);
      el.textContent = t >= 1 ? text : pre + fmt(target * eased) + post;
      if (t < 1) requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  }
  document.querySelectorAll('.stat b, .kpis .stat b').forEach(count);

  // Toasts leave by themselves.
  for (const alert of document.querySelectorAll('.toasts .alert-success, .toasts .alert-info')) {
    setTimeout(() => { alert.classList.add('leaving'); setTimeout(() => alert.remove(), 220); }, 4500);
  }

  // Tables with many rows get a search box, sticky header and pages. Rows are only hidden, never changed.
  function enhance(table) {
    if (table.closest('[data-plain], .no-enhance, .month') || table.classList.contains('no-enhance') || table.dataset.enhanced) return;
    const body = table.tBodies[0];
    if (!body) return;
    const rows = [...body.rows].filter(r => r.cells.length > 1);
    if (rows.length < 14) return;
    table.dataset.enhanced = '1';
    const size = 15;
    let page = 1, query = '';
    const holder = table.closest('.table-responsive') ?? table.parentElement;
    const wrap = document.createElement('div');
    wrap.className = 'table-wrap';
    const anchor = table.closest('.table-responsive') ?? table;
    anchor.parentNode.insertBefore(wrap, anchor);
    wrap.appendChild(anchor);
    const tools = document.createElement('div');
    tools.className = 'table-tools no-print';
    tools.innerHTML = '<div class="search"><svg class="icon"><use href="/icons/ui.svg#search"></use></svg><input class="form-control" type="search" aria-label="Search this table" placeholder="Search this table" /></div><span class="text-muted small" data-count></span>';
    wrap.parentNode.insertBefore(tools, wrap);
    const pager = document.createElement('div');
    pager.className = 'pager no-print';
    wrap.parentNode.insertBefore(pager, wrap.nextSibling);
    const render = () => {
      const q = query.toLowerCase();
      const hits = rows.filter(r => !q || r.textContent.toLowerCase().includes(q));
      const pages = Math.max(1, Math.ceil(hits.length / size));
      page = Math.min(page, pages);
      rows.forEach(r => r.classList.add('pg-hide'));
      hits.slice((page - 1) * size, page * size).forEach((r, i) => { r.classList.remove('pg-hide'); r.style.setProperty('--i', Math.min(i, 14)); });
      tools.querySelector('[data-count]').textContent = `${hits.length} of ${rows.length} rows`;
      pager.innerHTML = '';
      if (pages > 1) {
        const add = (label, to, opts = {}) => { const b = document.createElement('button'); b.type = 'button'; b.textContent = label; b.disabled = !!opts.off; if (opts.current) b.setAttribute('aria-current', 'true'); b.addEventListener('click', () => { page = to; render(); }); pager.appendChild(b); };
        add('‹', page - 1, { off: page === 1 });
        const shown = new Set([1, pages, page - 1, page, page + 1].filter(p => p >= 1 && p <= pages));
        let last = 0;
        for (const p of [...shown].sort((a, b) => a - b)) { if (p - last > 1) { const s = document.createElement('span'); s.textContent = '…'; pager.appendChild(s); } add(String(p), p, { current: p === page }); last = p; }
        add('›', page + 1, { off: page === pages });
      }
    };
    tools.querySelector('input').addEventListener('input', e => { query = e.target.value.trim(); page = 1; render(); });
    render();
  }
  const style = document.createElement('style');
  style.textContent = '.pg-hide{display:none!important}';
  document.head.appendChild(style);
  document.querySelectorAll('main .panel table.table').forEach(enhance);

  // Date range presets on report and dashboard filters: they only fill the two date fields.
  function applyRange(button) {
    const form = button.closest('form');
    const from = form?.querySelector('[name="from"]'), to = form?.querySelector('[name="to"]');
    if (!from || !to) return;
    const iso = d => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    const today = new Date(), range = button.dataset.range;
    let a = new Date(today), b = new Date(today);
    if (range === 'week') a.setDate(a.getDate() - 6);
    else if (range === 'month') a = new Date(today.getFullYear(), today.getMonth(), 1);
    else if (range === 'last') { a = new Date(today.getFullYear(), today.getMonth() - 1, 1); b = new Date(today.getFullYear(), today.getMonth(), 0); }
    else if (range === 'year') a = new Date(today.getFullYear(), 0, 1);
    from.value = iso(a); to.value = iso(b);
    form.requestSubmit();
  }
})();
