// Permission screen: search, select all / none, copy from a role or person, parent-child ticks, live menu preview and an unsaved-changes warning.
(() => {
  const form = document.getElementById('permForm'); if (!form) return;
  const boxes = [...form.querySelectorAll('input[name=permissions]')];
  const menus = form.querySelector('[data-perm-menus]');
  const initial = () => boxes.filter(b => b.checked).map(b => b.value).sort().join(',');
  const start = initial();
  const set = list => { const on = new Set(list.split(',').filter(Boolean)); boxes.forEach(b => b.checked = on.has(b.value)); sync(); };
  const sync = () => {
    // An action cannot be ticked without its module, and clearing a module clears its actions.
    boxes.filter(b => b.dataset.parent).forEach(c => { const p = boxes.find(b => b.value === c.dataset.parent); if (c.checked && p) p.checked = true; });
    boxes.filter(b => !b.dataset.parent).forEach(p => { if (!p.checked) boxes.filter(c => c.dataset.parent === p.value).forEach(c => c.checked = false); });
    const names = boxes.filter(b => b.checked && b.dataset.menus).flatMap(b => b.dataset.menus.split('|').filter(Boolean));
    menus.textContent = names.length ? names.join(', ') : 'Only the personal screens (My day, attendance, salary, profile).';
  };
  form.addEventListener('change', e => { if (e.target.name === 'permissions') sync(); });
  document.querySelector('[data-perm-all]').addEventListener('click', () => { boxes.forEach(b => b.checked = true); sync(); });
  document.querySelector('[data-perm-none]').addEventListener('click', () => { boxes.forEach(b => b.checked = false); sync(); });
  for (const key of ['role', 'copy']) document.querySelector(`[data-perm-${key}]`).addEventListener('change', e => {
    const o = e.target.selectedOptions[0]; if (o?.dataset.perms !== undefined && o.value) set(o.dataset.perms); e.target.value = '';
  });
  document.querySelector('[data-perm-search]').addEventListener('input', e => {
    const q = e.target.value.trim().toLowerCase(); let shown = 0;
    form.querySelectorAll('.perm-module').forEach(m => {
      const kids = [...m.querySelectorAll('.perm-child')];
      kids.forEach(k => k.hidden = q && !k.textContent.toLowerCase().includes(q) && !m.firstElementChild.textContent.toLowerCase().includes(q));
      const own = m.querySelector('.perm-line').textContent.toLowerCase().includes(q) || m.querySelector('.perm-desc').textContent.toLowerCase().includes(q);
      m.hidden = !!q && !own && kids.every(k => k.hidden); if (!m.hidden) shown++;
    });
    form.querySelector('[data-perm-empty]').hidden = shown > 0;
  });
  let saving = false;
  form.addEventListener('submit', () => { saving = true; });
  window.addEventListener('beforeunload', e => { if (!saving && initial() !== start) { e.preventDefault(); e.returnValue = ''; } });
  sync();
})();
