// Customer shop behaviour. Every page also works without this file; it adds the branch picker, location sorting,
// quantity steppers, picture gallery and small animations.
(() => {
  const body = document.body, base = body.dataset.base;
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // Pictures: a skeleton shows until they load; a broken file falls back to the illustration.
  document.querySelectorAll('.frame img').forEach(img => {
    const done = () => img.closest('.frame')?.classList.add('loaded');
    if (img.complete && img.naturalWidth) done(); else img.addEventListener('load', done, { once: true });
    img.addEventListener('error', () => { if (img.dataset.fallback && !img.dataset.failed) { img.dataset.failed = '1'; img.removeAttribute('srcset'); img.src = img.dataset.fallback; } done(); });
  });

  // Header shadow, toasts, stagger.
  const head = document.getElementById('head');
  const onScroll = () => head?.classList.toggle('stuck', scrollY > 6);
  addEventListener('scroll', onScroll, { passive: true }); onScroll();
  document.querySelectorAll('.s-toast.ok').forEach(t => setTimeout(() => { t.classList.add('leaving'); setTimeout(() => t.remove(), 220); }, 4200));
  document.querySelectorAll('.s-grid').forEach(g => [...g.children].forEach((c, i) => c.style.setProperty('--i', Math.min(i, 10))));

  // Cart badge bumps when the count changed since the last page.
  const count = document.querySelector('[data-cart-count]');
  if (count) {
    const now = count.textContent.trim(), before = sessionStorage.getItem('sm_cart');
    if (before !== null && before !== now && !reduced) count.classList.add('bump');
    sessionStorage.setItem('sm_cart', now);
  }

  // ---- branch picker ----
  const dialog = document.getElementById('branch-dialog'), list = dialog?.querySelector('[data-branch-list]'), tpl = document.getElementById('branch-card');
  let coords = null, timer;
  const esc = s => s ?? '';
  async function load() {
    const q = dialog.querySelector('[data-branch-search]').value.trim();
    const url = new URL(base + '/branches', location.origin);
    if (coords) { url.searchParams.set('lat', coords.lat); url.searchParams.set('lng', coords.lng); }
    if (q) url.searchParams.set('q', q);
    list.setAttribute('aria-busy', 'true');
    try {
      const rows = await (await fetch(url)).json();
      list.innerHTML = '';
      if (!rows.length) { list.innerHTML = '<p class="s-muted">No branch matches. Try another city or area.</p>'; return; }
      rows.forEach((b, i) => {
        const card = tpl.content.firstElementChild.cloneNode(true);
        card.style.animationDelay = Math.min(i, 8) * 30 + 'ms';
        card.querySelector('[name=branchId]').value = b.id;
        card.querySelector('[data-n]').textContent = b.name;
        card.querySelector('[data-a]').textContent = [b.address, b.area, b.city].filter(Boolean).join(', ');
        card.querySelector('[data-h]').textContent = 'Open ' + b.hours;
        const d = card.querySelector('[data-d]');
        if (b.distanceKm != null) { d.hidden = false; d.textContent = (i === 0 && coords ? 'Nearest · ' : '') + b.distanceKm + ' km away (straight line)'; }
        const slot = card.querySelector('.s-branch-img');
        if (b.imageId) slot.innerHTML = `<img src="/media/${b.imageId}?w=320" alt="" loading="lazy" />`; else slot.remove();
        list.appendChild(card);
      });
    } catch { list.innerHTML = '<p class="s-muted">The branch list could not be loaded. Please try again.</p>'; }
    finally { list.removeAttribute('aria-busy'); }
  }
  document.addEventListener('click', e => {
    if (e.target.closest('[data-branch-open]')) { dialog.showModal(); load(); }
    if (e.target.closest('[data-branch-close]')) dialog.close();
    if (e.target === dialog) dialog.close();
    const locate = e.target.closest('[data-locate]');
    if (locate) {
      const note = dialog.querySelector('[data-locate-note]');
      if (!navigator.geolocation) { note.textContent = 'This browser cannot share a location. Search for your city or area instead.'; return; }
      note.textContent = 'Asking for your location…';
      navigator.geolocation.getCurrentPosition(p => { coords = { lat: p.coords.latitude.toFixed(5), lng: p.coords.longitude.toFixed(5) }; note.textContent = 'Sorted by distance from you. Your position is not saved.'; load(); },
        () => { note.textContent = 'Location was not shared. Search for your city, area or branch instead.'; },
        { enableHighAccuracy: false, timeout: 10000, maximumAge: 300000 });
    }
  });
  dialog?.querySelector('[data-branch-search]')?.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(load, 200); });
  if (body.dataset.needBranch === '1' && dialog) setTimeout(() => { dialog.showModal(); load(); }, 250);

  // ---- quantity steppers ----
  document.addEventListener('click', e => {
    const step = e.target.closest('[data-step]');
    if (!step) return;
    const input = step.closest('.s-qty').querySelector('input');
    const max = +input.max || 20, next = Math.min(max, Math.max(+input.min || 1, (+input.value || 1) + +step.dataset.step));
    input.value = next;
    document.querySelectorAll(`input[data-qty-mirror="${input.name}"]`).forEach(m => m.value = next);
    if (input.dataset.auto) input.form.requestSubmit();
  });
  document.querySelectorAll('input[data-auto]').forEach(i => i.addEventListener('change', () => i.form.requestSubmit()));

  // ---- gallery + full-screen preview ----
  const main = document.querySelector('[data-gallery-main]');
  document.querySelectorAll('[data-thumb]').forEach(t => t.addEventListener('click', () => {
    const img = main.querySelector('img'); img.style.opacity = 0;
    setTimeout(() => { img.src = t.dataset.thumb; img.srcset = ''; img.style.opacity = 1; }, reduced ? 0 : 120);
    document.querySelectorAll('[data-thumb]').forEach(x => x.setAttribute('aria-current', x === t ? 'true' : 'false'));
  }));
  const box = document.getElementById('lightbox');
  document.addEventListener('click', e => {
    const img = e.target.closest('img[data-zoom="1"]');
    if (img && box) { box.querySelector('img').src = img.currentSrc.replace(/w=\d+/, 'w=1600'); box.showModal(); }
    if (e.target.closest('[data-lightbox-close]') || e.target === box) box.close();
  });

  // ---- sign in / register tabs ----
  document.querySelectorAll('[data-tab]').forEach(t => t.addEventListener('click', () => {
    document.querySelectorAll('[data-tab]').forEach(x => x.setAttribute('aria-selected', x === t ? 'true' : 'false'));
    document.querySelectorAll('[data-pane]').forEach(p => p.hidden = p.dataset.pane !== t.dataset.tab);
  }));

  // ---- hero banners rotate gently ----
  const slides = [...document.querySelectorAll('[data-slide]')];
  if (slides.length > 1 && !reduced) { let i = 0; setInterval(() => { slides[i].style.opacity = 0; i = (i + 1) % slides.length; slides[i].style.opacity = 1; }, 6000); }

  // ---- forms show they are working and cannot be sent twice ----
  document.addEventListener('submit', e => {
    const f = e.target; if (f.dataset.sent) { e.preventDefault(); return; }
    if (f.method.toLowerCase() === 'post') { f.dataset.sent = '1'; setTimeout(() => f.querySelectorAll('button:not([type=button])').forEach(b => b.disabled = true), 0); setTimeout(() => { delete f.dataset.sent; f.querySelectorAll('button').forEach(b => b.disabled = false); }, 8000); }
  });
})();
// Forms that ask first (data-confirm) use the browser's own confirm box on the shop.
document.addEventListener('submit', e => { const q = e.target.dataset?.confirm; if (q && !confirm(q)) e.preventDefault(); }, true);

// ---- share a look: the phone's own share sheet, or copy the link ----
document.addEventListener('click', async e => {
  const b = e.target.closest('[data-share]'); if (!b) return;
  const url = new URL(b.dataset.url, location.origin).href;
  try { if (navigator.share) await navigator.share({ title: b.dataset.title, url }); else { await navigator.clipboard.writeText(url); b.setAttribute('aria-label', 'Link copied'); b.title = 'Link copied'; } } catch { /* the customer closed the sheet */ }
});

// ---- installable app: the service worker only keeps pictures and styles, never pages or accounts ----
if ('serviceWorker' in navigator && location.protocol === 'https:' || location.hostname === 'localhost') {
  const base = document.querySelector('link[rel=manifest]')?.href.replace(/manifest\.webmanifest$/, '');
  if (base && 'serviceWorker' in navigator) navigator.serviceWorker.register(base + 'sw.js', { scope: new URL(base).pathname }).then(reg => {
    reg.addEventListener('updatefound', () => { const w = reg.installing; w?.addEventListener('statechange', () => { if (w.state === 'installed' && navigator.serviceWorker.controller) document.dispatchEvent(new CustomEvent('shop:update')); }); });
  }).catch(() => { });
}
