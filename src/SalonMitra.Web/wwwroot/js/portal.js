// Booking portal: running total of chosen services, busy buttons, and the sign-in / register switch. No inline script is allowed by the page policy.
(() => {
  const tiles = [...document.querySelectorAll('.pt-tile input[name=serviceIds]')];
  const bar = document.querySelector('[data-summary]');
  if (tiles.length && bar) {
    const update = () => {
      const on = tiles.filter(t => t.checked);
      const minutes = on.reduce((a, t) => a + Number(t.dataset.min || 0), 0), price = on.reduce((a, t) => a + Number(t.dataset.price || 0), 0);
      bar.hidden = on.length === 0;
      bar.querySelector('[data-count]').textContent = on.length + (on.length === 1 ? ' service' : ' services');
      bar.querySelector('[data-detail]').textContent = minutes + ' min · ' + new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(price);
    };
    tiles.forEach(t => t.addEventListener('change', update)); update();
    bar.querySelector('[data-go]')?.addEventListener('click', () => document.getElementById('when')?.scrollIntoView({ behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }));
  }
  document.addEventListener('submit', e => { const b = e.target.querySelector('button.pt-btn:not([type=button])'); if (b && !e.defaultPrevented) setTimeout(() => b.classList.add('busy'), 0); });
  document.querySelectorAll('[data-tabs]').forEach(group => {
    const buttons = [...group.querySelectorAll('[role=tab]')];
    buttons.forEach(b => b.addEventListener('click', () => buttons.forEach(o => { const on = o === b; o.setAttribute('aria-selected', on); document.getElementById(o.getAttribute('aria-controls')).hidden = !on; })));
  });
})();
