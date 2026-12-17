// Waiting-room screen (polls every 5 seconds, nothing sensitive is sent) and the small helpers of the queue desk.
(() => {
  const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const url = document.body.dataset.board;
  if (url) {
    const serving = document.getElementById('serving'), waiting = document.getElementById('waiting');
    const tick = async () => {
      try {
        const r = await fetch(url, { cache: 'no-store' }); if (!r.ok) return; const b = await r.json();
        serving.innerHTML = b.serving.length ? b.serving.map(s => `<div class="token big"><b>${esc(s.number)}</b><span>${esc(s.name)}${s.staff ? ' · ' + esc(s.staff) : ''}</span></div>`).join('') : '<p class="none">Please wait to be called</p>';
        waiting.innerHTML = b.waiting.length ? b.waiting.map(w => `<div class="token ${w.priority ? 'prio' : ''}"><b>${esc(w.number)}</b></div>`).join('') : '<p class="none">No one is waiting</p>';
        document.getElementById('count').textContent = b.waitingCount; document.getElementById('mins').textContent = b.waitMinutes;
      } catch { /* the screen keeps the last picture when the network drops */ }
    };
    setInterval(tick, 5000);
  }
  document.querySelectorAll('[data-print]').forEach(b => b.addEventListener('click', () => window.print()));
  document.querySelectorAll('[data-autosubmit]').forEach(s => s.addEventListener('change', () => s.form.submit()));
  document.querySelectorAll('[data-copy]').forEach(b => b.addEventListener('click', async () => { try { await navigator.clipboard.writeText(b.dataset.copy); b.textContent = 'Link copied'; } catch { prompt('Copy this link', b.dataset.copy); } }));
})();
