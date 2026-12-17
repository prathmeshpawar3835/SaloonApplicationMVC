(() => {
  const root = document.querySelector('.assistant, [data-assistant]'); if (!root) return;
  const chat = document.getElementById('chat'), form = document.getElementById('chat-form'), input = document.getElementById('q');
  const url = root.dataset.ask, token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
  const add = (text, who, src, extra) => {
    chat.querySelector('.empty')?.remove();
    const b = document.createElement('div'); b.className = 'bubble ' + who; b.textContent = text; // text only, never HTML
    if (src) { const s = document.createElement('small'); s.className = 'src'; s.textContent = src === 'ai' ? 'AI-written from your data' : 'Automated answer'; b.append(s); }
    (extra?.links || []).forEach(l => { if (typeof l.url === 'string' && l.url.startsWith('/')) { const a = document.createElement('a'); a.href = l.url; a.textContent = l.text; a.className = 'ans-link'; b.append(a); } });
    if (extra?.id && token && root.dataset.feedback) {
      const bar = document.createElement('span'); bar.className = 'fb';
      [['👍', 1], ['👎', -1]].forEach(([label, value]) => { const x = document.createElement('button'); x.type = 'button'; x.textContent = label; x.setAttribute('aria-label', value > 0 ? 'Helpful' : 'Not helpful'); x.addEventListener('click', async () => { await fetch(root.dataset.feedback, { method: 'POST', body: new URLSearchParams({ id: extra.id, value, __RequestVerificationToken: token }) }); bar.textContent = 'Thanks for the feedback'; }); bar.append(x); });
      b.append(bar);
    }
    chat.append(b); chat.scrollTop = chat.scrollHeight; return b;
  };
  const ask = async q => {
    if (!q.trim()) return; add(q, 'me'); input.value = ''; const wait = add('Thinking…', 'bot');
    const data = new URLSearchParams({ question: q }); if (token) data.append('__RequestVerificationToken', token);
    try {
      const r = await fetch(url, { method: 'POST', body: data });
      const j = await r.json().catch(() => ({}));
      wait.remove(); add(r.ok ? j.text : (j.error || 'The assistant could not answer. Please try again.'), 'bot', r.ok ? j.source : null, r.ok ? j : null);
    } catch { wait.remove(); add('No connection. Please try again.', 'bot'); }
  };
  form.addEventListener('submit', e => { e.preventDefault(); ask(input.value); });
  document.querySelectorAll('.chip[data-q]').forEach(c => c.addEventListener('click', () => ask(c.dataset.q)));
  chat.scrollTop = chat.scrollHeight;
  const open = document.getElementById('ai-open'), panel = document.getElementById('ai-panel');
  if (open && panel) { open.addEventListener('click', () => { panel.hidden = !panel.hidden; open.setAttribute('aria-expanded', String(!panel.hidden)); if (!panel.hidden) input.focus(); }); document.getElementById('ai-close').addEventListener('click', () => { panel.hidden = true; open.setAttribute('aria-expanded', 'false'); }); }
})();
