// Owner picture manager: drag and drop, preview, crop position and zoom, replace and delete.
// The server cuts the real crop; this panel shows the same crop so what you see is what customers get.
(() => {
  const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
  const dlg = document.getElementById('crop-dialog');
  if (!dlg) return;
  const canvas = dlg.querySelector('canvas'), zoomInput = dlg.querySelector('[name=zoom]'), altInput = dlg.querySelector('[name=alt]'), note = dlg.querySelector('[data-crop-note]');
  const post = async (url, data) => {
    data.append('__RequestVerificationToken', token);
    const r = await fetch(url, { method: 'POST', body: data, headers: { 'X-Requested-With': 'fetch' } });
    const j = await r.json().catch(() => ({}));
    if (!r.ok) throw new Error(j.error || 'That did not work. Please try again.');
    return j;
  };
  const say = (text, bad) => { const t = document.createElement('div'); t.className = 'alert ' + (bad ? 'alert-danger' : 'alert-success'); t.textContent = text; document.querySelector('.toasts')?.appendChild(t); setTimeout(() => t.remove(), 4500); };

  let state = null;
  function draw() {
    const { img, ratio, fx, fy, zoom } = state;
    const ctx = canvas.getContext('2d');
    const r = ratio ? ratio[0] / ratio[1] : img.width / img.height;
    canvas.width = 480; canvas.height = Math.round(480 / r);
    let cw, ch;
    if (ratio) { if (img.width / img.height > r) { ch = img.height; cw = ch * r; } else { cw = img.width; ch = cw / r; } cw /= zoom; ch /= zoom; } else { cw = img.width; ch = img.height; }
    const left = Math.min(Math.max(fx * img.width - cw / 2, 0), img.width - cw), top = Math.min(Math.max(fy * img.height - ch / 2, 0), img.height - ch);
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.drawImage(img, left, top, cw, ch, 0, 0, canvas.width, canvas.height);
    state.cw = cw; state.ch = ch;
  }
  function open(config) {
    state = { fx: .5, fy: .5, zoom: 1, ...config };
    zoomInput.value = state.zoom; altInput.value = state.alt ?? '';
    zoomInput.closest('label').hidden = !state.ratio;
    note.textContent = state.ratio ? 'Drag the picture to choose what stays in view. Customers see exactly this crop.' : 'Products are shown whole, never cropped. You can add a short description of the picture.';
    canvas.style.aspectRatio = state.ratio ? state.ratio[0] + ' / ' + state.ratio[1] : '';
    dlg.querySelector('[data-crop-save]').disabled = true;
    dlg.showModal();
    const img = new Image();
    img.onload = () => { state.img = img; draw(); dlg.querySelector('[data-crop-save]').disabled = false; };
    img.src = config.src;
  }
  // Dragging moves the crop centre.
  let drag = null;
  canvas.addEventListener('pointerdown', e => { if (!state?.ratio) return; drag = { x: e.clientX, y: e.clientY }; canvas.setPointerCapture(e.pointerId); canvas.style.cursor = 'grabbing'; });
  canvas.addEventListener('pointermove', e => {
    if (!drag || !state?.img) return;
    const k = state.cw / canvas.getBoundingClientRect().width;
    state.fx = Math.min(1, Math.max(0, state.fx - (e.clientX - drag.x) * k / state.img.width));
    state.fy = Math.min(1, Math.max(0, state.fy - (e.clientY - drag.y) * k / state.img.height));
    drag = { x: e.clientX, y: e.clientY }; draw();
  });
  canvas.addEventListener('pointerup', () => { drag = null; canvas.style.cursor = ''; });
  zoomInput.addEventListener('input', () => { state.zoom = +zoomInput.value; draw(); });
  dlg.querySelector('[data-crop-cancel]').addEventListener('click', () => { dlg.close(); next(); });

  const queue = [];
  function next() { if (!dlg.open && queue.length) queue.shift()(); }
  dlg.querySelector('[data-crop-save]').addEventListener('click', async () => {
    const btn = dlg.querySelector('[data-crop-save]'); btn.disabled = true; btn.classList.add('is-busy');
    try { await state.save({ fx: state.fx.toFixed(3), fy: state.fy.toFixed(3), zoom: state.zoom, alt: altInput.value }); dlg.close(); say('Picture saved.'); setTimeout(() => (queue.length ? next() : location.reload()), 250); }
    catch (e) { say(e.message, true); btn.disabled = false; btn.classList.remove('is-busy'); }
  });

  for (const box of document.querySelectorAll('[data-images]')) {
    const kind = box.dataset.kind, item = box.dataset.item, ratio = box.dataset.ratio ? box.dataset.ratio.split(':').map(Number) : null;
    const max = +box.dataset.max, input = box.querySelector('input[type=file]'), zone = box.querySelector('[data-drop]');
    const handle = files => {
      const have = box.querySelectorAll('.img-tile').length;
      let room = max - have;
      for (const file of files) {
        if (!/^image\/(png|jpeg|webp)$/.test(file.type)) { say(file.name + ' is not a JPG, PNG or WEBP picture.', true); continue; }
        if (file.size > 10 * 1024 * 1024) { say(file.name + ' is bigger than 10 MB.', true); continue; }
        if (room-- <= 0) { say('This item can have up to ' + max + ' picture' + (max > 1 ? 's' : '') + '. Delete one first.', true); break; }
        const url = URL.createObjectURL(file);
        queue.push(() => open({ src: url, ratio, save: async v => { const d = new FormData(); d.append('kind', kind); d.append('itemId', item); d.append('file', file); d.append('fx', v.fx); d.append('fy', v.fy); d.append('zoom', v.zoom); d.append('alt', v.alt); await post('/Owner/Storefront/Upload', d); } }));
      }
      next();
    };
    input.addEventListener('change', () => { handle([...input.files]); input.value = ''; });
    zone.addEventListener('dragover', e => { e.preventDefault(); zone.classList.add('over'); });
    zone.addEventListener('dragleave', () => zone.classList.remove('over'));
    zone.addEventListener('drop', e => { e.preventDefault(); zone.classList.remove('over'); handle([...e.dataTransfer.files]); });
    zone.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); input.click(); } });
    box.addEventListener('click', async e => {
      const tile = e.target.closest('.img-tile');
      if (!tile) return;
      const id = tile.dataset.id;
      if (e.target.closest('[data-img-delete]')) {
        if (!confirm('Delete this picture? The original file is removed too.')) return;
        try { const d = new FormData(); d.append('id', id); await post('/Owner/Storefront/DeleteImage', d); tile.remove(); say('Picture deleted.'); } catch (x) { say(x.message, true); }
      }
      if (e.target.closest('[data-img-edit]')) {
        open({ src: `/media/${id}/source?w=1280`, ratio, fx: +tile.dataset.fx, fy: +tile.dataset.fy, zoom: +tile.dataset.zoom, alt: tile.dataset.alt,
          save: async v => { const d = new FormData(); d.append('id', id); d.append('fx', v.fx); d.append('fy', v.fy); d.append('zoom', v.zoom); d.append('alt', v.alt); await post('/Owner/Storefront/EditImage', d); } });
      }
    });
  }
  // Fix: replacing a single-picture slot means deleting the current one first (the server enforces the limit).
})();
